    /// <summary>
    /// Aplica un cambio directo de precio a productos seleccionados o filtrados desde el catálogo.
    /// Actualiza Producto.PrecioVenta, crea historial y permite revertir.
    /// </summary>

using TheBuryProject.Validation;
using ClosedXML.Excel;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using System.Text.Json;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Moneda;
using TheBuryProject.Services.Planillas;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Services;

/// <summary>
/// Implementación del servicio de gestión de precios con historial
/// </summary>
public class PrecioService : IPrecioService
{
    private readonly AppDbContext _context;
    private readonly ILogger<PrecioService> _logger;
    private readonly ICurrentUserService _currentUserService;
    private readonly IConfiguration _configuration;

    public PrecioService(
        AppDbContext context,
        ILogger<PrecioService> logger,
        ICurrentUserService currentUserService,
        IConfiguration configuration)
    {
        _context = context;
        _logger = logger;
        _currentUserService = currentUserService;
        _configuration = configuration;
    }

    private string GetCurrentUser() =>
        _currentUserService.GetUsername();

    #region Gestión de Listas de Precios

    public async Task<List<ListaPrecio>> GetAllListasAsync(bool soloActivas = true)
    {
        var query = _context.ListasPrecios
            .AsNoTracking()
            .Where(l => !l.IsDeleted)
            .AsQueryable();

        if (soloActivas)
            query = query.Where(l => l.Activa);

        return await query
            .OrderBy(l => l.Orden)
            .ThenBy(l => l.Nombre)
            .ToListAsync();
    }

    public async Task<ListaPrecio?> GetListaByIdAsync(int id)
    {
        return await _context.ListasPrecios
            .AsNoTracking()
            .Include(l => l.Precios)
            .FirstOrDefaultAsync(l => l.Id == id && !l.IsDeleted);
    }

    public async Task<ListaPrecio?> GetListaPredeterminadaAsync()
    {
        return await _context.ListasPrecios
            .AsNoTracking()
            .FirstOrDefaultAsync(l => l.EsPredeterminada && l.Activa && !l.IsDeleted);
    }

    public async Task<ListaPrecio> CreateListaAsync(ListaPrecio lista)
    {
        NormalizarYValidarLista(lista);
        await ValidarCodigoUnicoAsync(lista.Codigo, excluirId: null);

        using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            // Si es predeterminada, quitar flag de otras
            if (lista.EsPredeterminada)
                await QuitarPredeterminadaAOtrasAsync(excluirId: null);

            _context.ListasPrecios.Add(lista);
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (DbUpdateException ex)
        {
            await transaction.RollbackAsync();
            _context.Entry(lista).State = EntityState.Detached;
            _logger.LogWarning(ex, "No se pudo crear la lista de precios {Codigo}", lista.Codigo);
            throw new InvalidOperationException(
                "No se pudo guardar la lista: otro usuario creó una lista con el mismo código o la marcó como predeterminada al mismo tiempo. Recargá e intentá de nuevo.");
        }

        _logger.LogInformation("Lista de precios creada: {Nombre} por {User}",
            lista.Nombre, GetCurrentUser());

        return lista;
    }

    public async Task<ListaPrecio> UpdateListaAsync(ListaPrecio lista, byte[] rowVersion)
    {
        var existing = await _context.ListasPrecios.FirstOrDefaultAsync(l => l.Id == lista.Id && !l.IsDeleted);
        if (existing == null)
            throw new InvalidOperationException($"Lista de precios {lista.Id} no encontrada");

        if (rowVersion == null || rowVersion.Length == 0)
            throw new InvalidOperationException("RowVersion es requerido para actualizar la lista de precios");

        // Los valores se validan sobre una copia: si algo falla, la entidad rastreada no queda modificada.
        var propuesta = new ListaPrecio
        {
            Id = existing.Id,
            Nombre = lista.Nombre,
            Codigo = lista.Codigo,
            Tipo = lista.Tipo,
            Descripcion = lista.Descripcion,
            MargenPorcentaje = lista.MargenPorcentaje,
            MargenMinimoPorcentaje = lista.MargenMinimoPorcentaje,
            RecargoPorcentaje = lista.RecargoPorcentaje,
            CantidadCuotas = lista.CantidadCuotas,
            ReglaRedondeo = lista.ReglaRedondeo,
            Activa = lista.Activa,
            EsPredeterminada = lista.EsPredeterminada,
            Orden = lista.Orden,
            ReglasJson = lista.ReglasJson,
            Notas = lista.Notas
        };
        NormalizarYValidarLista(propuesta);
        await ValidarCodigoUnicoAsync(propuesta.Codigo, excluirId: existing.Id);

        // La predeterminada define el precio que usan Venta y Cotización: no se la deja sin predeterminada
        // por una edición; primero hay que designar otra.
        if (existing.EsPredeterminada && !propuesta.EsPredeterminada)
            throw new InvalidOperationException(
                "Esta es la lista predeterminada. Para dejar de usarla como tal, designá otra lista como predeterminada.");

        _context.Entry(existing).Property(e => e.RowVersion).OriginalValue = rowVersion;

        using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            // Si se marca como predeterminada, quitar flag de otras
            if (propuesta.EsPredeterminada && !existing.EsPredeterminada)
                await QuitarPredeterminadaAOtrasAsync(excluirId: existing.Id);

            existing.Nombre = propuesta.Nombre;
            existing.Codigo = propuesta.Codigo;
            existing.Tipo = propuesta.Tipo;
            existing.Descripcion = propuesta.Descripcion;
            existing.MargenPorcentaje = propuesta.MargenPorcentaje;
            existing.MargenMinimoPorcentaje = propuesta.MargenMinimoPorcentaje;
            existing.RecargoPorcentaje = propuesta.RecargoPorcentaje;
            existing.CantidadCuotas = propuesta.CantidadCuotas;
            existing.ReglaRedondeo = propuesta.ReglaRedondeo;
            existing.Activa = propuesta.Activa;
            existing.EsPredeterminada = propuesta.EsPredeterminada;
            existing.Orden = propuesta.Orden;
            existing.ReglasJson = propuesta.ReglasJson;
            existing.Notas = propuesta.Notas;

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync();
            throw;
        }
        catch (DbUpdateException ex)
        {
            await transaction.RollbackAsync();
            _logger.LogWarning(ex, "No se pudo actualizar la lista de precios {Id}", existing.Id);
            throw new InvalidOperationException(
                "No se pudo guardar la lista: otro usuario creó una lista con el mismo código o la marcó como predeterminada al mismo tiempo. Recargá e intentá de nuevo.");
        }

        _logger.LogInformation("Lista de precios actualizada: {Id} por {User}",
            lista.Id, GetCurrentUser());

        return existing;
    }

    public async Task<bool> DeleteListaAsync(int id, byte[] rowVersion)
    {
        var lista = await _context.ListasPrecios.FirstOrDefaultAsync(l => l.Id == id && !l.IsDeleted);
        if (lista == null)
            return false;

        if (rowVersion == null || rowVersion.Length == 0)
            throw new InvalidOperationException("RowVersion es requerido para eliminar la lista de precios");

        if (lista.EsPredeterminada)
            throw new InvalidOperationException(
                "No se puede dar de baja la lista predeterminada: define el precio de Venta y Cotización. Designá otra lista como predeterminada primero.");

        var usadaPorMercadoLibre = await _context.MercadoLibreConfiguraciones
            .AnyAsync(c => c.ListaPrecioId == id && !c.IsDeleted);
        if (usadaPorMercadoLibre)
            throw new InvalidOperationException(
                "No se puede dar de baja la lista: la usa la configuración de Mercado Libre. Elegí otra lista allí primero.");

        _context.Entry(lista).Property(e => e.RowVersion).OriginalValue = rowVersion;

        // Baja lógica: los precios y el historial de la lista se conservan (FK Restrict, nunca se borran).
        lista.IsDeleted = true;
        lista.Activa = false;
        lista.EsPredeterminada = false;

        await _context.SaveChangesAsync();

        _logger.LogInformation("Lista de precios eliminada: {Id} por {User}",
            id, GetCurrentUser());

        return true;
    }

    private static readonly string[] ReglasRedondeoValidas = { "ninguno", "unidad", "decena", "centena" };

    /// <summary>
    /// Normaliza (recorta, código en mayúsculas, textos vacíos a null) y valida las reglas de una lista de precios.
    /// Lanza <see cref="InvalidOperationException"/> con un mensaje apto para mostrar al usuario.
    /// </summary>
    private static void NormalizarYValidarLista(ListaPrecio lista)
    {
        lista.Nombre = (lista.Nombre ?? string.Empty).Trim();
        lista.Codigo = (lista.Codigo ?? string.Empty).Trim().ToUpperInvariant();
        lista.Descripcion = string.IsNullOrWhiteSpace(lista.Descripcion) ? null : lista.Descripcion.Trim();
        lista.Notas = string.IsNullOrWhiteSpace(lista.Notas) ? null : lista.Notas.Trim();
        lista.ReglaRedondeo = string.IsNullOrWhiteSpace(lista.ReglaRedondeo) ? null : lista.ReglaRedondeo.Trim().ToLowerInvariant();
        lista.ReglasJson = string.IsNullOrWhiteSpace(lista.ReglasJson) ? null : lista.ReglasJson.Trim();

        if (lista.Nombre.Length == 0)
            throw new InvalidOperationException("El nombre de la lista es obligatorio.");
        if (lista.Nombre.Length > 100)
            throw new InvalidOperationException("El nombre no puede superar los 100 caracteres.");
        if (lista.Codigo.Length == 0)
            throw new InvalidOperationException("El código de la lista es obligatorio.");
        if (lista.Codigo.Length > 20)
            throw new InvalidOperationException("El código no puede superar los 20 caracteres.");
        if (!Enum.IsDefined(lista.Tipo))
            throw new InvalidOperationException("El tipo de lista no es válido.");

        LongitudTexto.Validar(lista.Descripcion, 500, "La descripción");
        LongitudTexto.Validar(lista.Notas, 1000, "Las notas");

        ValidarPorcentajeLista(lista.MargenPorcentaje, "El margen");
        ValidarPorcentajeLista(lista.MargenMinimoPorcentaje, "El margen mínimo");
        ValidarPorcentajeLista(lista.RecargoPorcentaje, "El recargo");

        if (lista.MargenPorcentaje.HasValue && lista.MargenMinimoPorcentaje.HasValue
            && lista.MargenMinimoPorcentaje.Value > lista.MargenPorcentaje.Value)
            throw new InvalidOperationException("El margen mínimo no puede ser mayor que el margen de la lista.");

        if (lista.CantidadCuotas.HasValue && (lista.CantidadCuotas.Value < 1 || lista.CantidadCuotas.Value > 60))
            throw new InvalidOperationException("La cantidad de cuotas debe estar entre 1 y 60.");

        if (lista.ReglaRedondeo != null && !ReglasRedondeoValidas.Contains(lista.ReglaRedondeo))
            throw new InvalidOperationException("La regla de redondeo debe ser: ninguno, unidad, decena o centena.");

        if (lista.ReglasJson != null)
        {
            try
            {
                using var _ = JsonDocument.Parse(lista.ReglasJson);
            }
            catch (JsonException)
            {
                throw new InvalidOperationException("Las reglas adicionales no son un JSON válido.");
            }
        }

        if (lista.EsPredeterminada && !lista.Activa)
            throw new InvalidOperationException("La lista predeterminada tiene que estar activa.");
    }

    private static void ValidarPorcentajeLista(decimal? valor, string campo)
    {
        if (!valor.HasValue)
            return;

        // Columna decimal(5,2): hasta 999,99 con dos decimales.
        if (valor.Value < 0 || valor.Value > 999.99m || decimal.Round(valor.Value, 2) != valor.Value)
            throw new InvalidOperationException($"{campo} debe estar entre 0 y 999,99 (hasta dos decimales).");
    }

    private async Task ValidarCodigoUnicoAsync(string codigoNormalizado, int? excluirId)
    {
        var existe = await _context.ListasPrecios
            .AnyAsync(l => !l.IsDeleted
                        && l.Codigo.ToUpper() == codigoNormalizado
                        && (excluirId == null || l.Id != excluirId.Value));
        if (existe)
            throw new InvalidOperationException($"Ya existe una lista con el código {codigoNormalizado}.");
    }

    private async Task QuitarPredeterminadaAOtrasAsync(int? excluirId)
    {
        var now = DateTime.UtcNow;
        var user = GetCurrentUser();

        await _context.ListasPrecios
            .Where(l => l.EsPredeterminada && !l.IsDeleted && (excluirId == null || l.Id != excluirId.Value))
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(l => l.EsPredeterminada, false)
                .SetProperty(l => l.UpdatedAt, now)
                .SetProperty(l => l.UpdatedBy, user));
    }

    public async Task<List<ListaPrecioResumen>> GetResumenListasAsync()
    {
        var listas = await _context.ListasPrecios
            .AsNoTracking()
            .Where(l => !l.IsDeleted)
            .OrderBy(l => l.Orden).ThenBy(l => l.Nombre)
            .ToListAsync();

        var conteos = await _context.ProductosPrecios
            .AsNoTracking()
            .Where(p => p.EsVigente && !p.IsDeleted && !p.Producto.IsDeleted)
            .GroupBy(p => p.ListaId)
            .Select(g => new { ListaId = g.Key, Cantidad = g.Count() })
            .ToDictionaryAsync(x => x.ListaId, x => x.Cantidad);

        return listas.Select(l => new ListaPrecioResumen
        {
            Lista = l,
            PreciosVigentes = conteos.GetValueOrDefault(l.Id)
        }).ToList();
    }

    public async Task<ListaPreciosPagina> GetPreciosDeListaAsync(int listaId, string? busqueda, int pagina, int tamano)
    {
        tamano = Math.Clamp(tamano, 5, 100);
        pagina = Math.Max(1, pagina);

        var query = _context.Productos.AsNoTracking().Where(p => !p.IsDeleted);
        if (!string.IsNullOrWhiteSpace(busqueda))
        {
            var b = busqueda.Trim().ToLower();
            query = query.Where(p => p.Codigo.ToLower().Contains(b) || p.Nombre.ToLower().Contains(b));
        }

        var total = await query.CountAsync();
        var totalPaginas = Math.Max(1, (int)Math.Ceiling(total / (double)tamano));
        pagina = Math.Min(pagina, totalPaginas);

        var productos = await query
            .OrderBy(p => p.Codigo)
            .Skip((pagina - 1) * tamano).Take(tamano)
            .Select(p => new { p.Id, p.Codigo, p.Nombre, p.PrecioCompra, p.PrecioVenta, p.PrecioCompraUsd, p.PrecioVentaUsd })
            .ToListAsync();

        var ids = productos.Select(p => p.Id).ToList();
        var vigentes = await _context.ProductosPrecios
            .AsNoTracking()
            .Where(p => ids.Contains(p.ProductoId) && p.ListaId == listaId && p.EsVigente && !p.IsDeleted)
            .ToListAsync();
        var porProducto = vigentes
            .GroupBy(p => p.ProductoId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.VigenciaDesde).First());

        return new ListaPreciosPagina
        {
            Pagina = pagina,
            TotalPaginas = totalPaginas,
            Total = total,
            Items = productos.Select(p =>
            {
                porProducto.TryGetValue(p.Id, out var v);
                return new ListaPrecioFilaProducto
                {
                    ProductoId = p.Id,
                    Codigo = p.Codigo,
                    Nombre = p.Nombre,
                    CostoProducto = p.PrecioCompra,
                    PrecioBase = p.PrecioVenta,
                    PrecioEnLista = v?.Precio,
                    CostoProductoUsd = p.PrecioCompra > 0m ? p.PrecioCompraUsd : null,
                    PrecioBaseUsd = p.PrecioVentaUsd,
                    PrecioEnListaUsd = v?.PrecioUsd,
                    CostoEnLista = v?.Costo,
                    MargenPorcentaje = v?.MargenPorcentaje,
                    VigenciaDesde = v?.VigenciaDesde,
                    EsManual = v?.EsManual
                };
            }).ToList()
        };
    }

    public decimal CalcularPrecioSugerido(ListaPrecio lista, decimal costo)
    {
        decimal precio = costo;

        if (lista.MargenPorcentaje.HasValue && lista.MargenPorcentaje.Value > 0)
            precio = costo * (1 + lista.MargenPorcentaje.Value / 100);

        if (lista.RecargoPorcentaje.HasValue && lista.RecargoPorcentaje.Value > 0)
            precio = precio * (1 + lista.RecargoPorcentaje.Value / 100);

        return AplicarRedondeo(precio, lista.ReglaRedondeo);
    }

    #endregion

    #region Cambio Directo de Precio (Catalogo)

    public async Task<ResultadoAplicacionPrecios> AplicarCambioPrecioDirectoAsync(
        AplicarCambioPrecioDirectoViewModel model)
    {
        if (model?.Motivo != null && model.Motivo.Trim().Length > 1000)
            return new ResultadoAplicacionPrecios { Exitoso = false, Mensaje = "El motivo no puede superar los 1000 caracteres." };

        if (model == null)
        {
            return new ResultadoAplicacionPrecios
            {
                Exitoso = false,
                Mensaje = "Solicitud invalida."
            };
        }

        if (model.ValorPorcentaje == 0)
        {
            return new ResultadoAplicacionPrecios
            {
                Exitoso = false,
                Mensaje = "El porcentaje no puede ser 0."
            };
        }

        var alcance = model.Alcance?.Trim().ToLowerInvariant();
        if (alcance != "seleccionados" && alcance != "filtrados")
        {
            return new ResultadoAplicacionPrecios
            {
                Exitoso = false,
                Mensaje = "Alcance no valido."
            };
        }

        var query = _context.Productos
            .Where(p => !p.IsDeleted)
            .AsQueryable();
        var alcanceAcotado = false;

        if (alcance == "seleccionados")
        {
            var productoIds = ParseProductoIds(model.ProductoIdsText);
            if (!productoIds.Any())
            {
                return new ResultadoAplicacionPrecios
                {
                    Exitoso = false,
                    Mensaje = "No se encontraron productos validos para aplicar el cambio."
                };
            }

            query = query.Where(p => productoIds.Contains(p.Id));
        }
        else
        {
            if (string.IsNullOrWhiteSpace(model.FiltrosJson))
            {
                return new ResultadoAplicacionPrecios
                {
                    Exitoso = false,
                    Mensaje = "Filtros invalidos para aplicar el cambio."
                };
            }

            FiltrosCatalogoDto? filtros;
            try
            {
                filtros = JsonSerializer.Deserialize<FiltrosCatalogoDto>(
                    model.FiltrosJson,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            }
            catch (JsonException ex)
            {
                _logger.LogWarning(ex, "Error al deserializar filtros de catalogo: {FiltrosJson}", model.FiltrosJson);
                return new ResultadoAplicacionPrecios
                {
                    Exitoso = false,
                    Mensaje = "Filtros invalidos para aplicar el cambio."
                };
            }

            if (filtros == null)
            {
                return new ResultadoAplicacionPrecios
                {
                    Exitoso = false,
                    Mensaje = "Filtros invalidos para aplicar el cambio."
                };
            }

            if (filtros.CategoriaId.HasValue && filtros.CategoriaId > 0)
            {
                query = query.Where(p => p.CategoriaId == filtros.CategoriaId);
                alcanceAcotado = true;
            }

            if (filtros.MarcaId.HasValue && filtros.MarcaId > 0)
            {
                query = query.Where(p => p.MarcaId == filtros.MarcaId);
                alcanceAcotado = true;
            }

            if (!string.IsNullOrWhiteSpace(filtros.Busqueda))
            {
                alcanceAcotado = true;
                var busqueda = filtros.Busqueda.Trim().ToLowerInvariant();
                query = query.Where(p =>
                    p.Codigo.ToLower().Contains(busqueda) ||
                    p.Nombre.ToLower().Contains(busqueda) ||
                    (p.Descripcion != null && p.Descripcion.ToLower().Contains(busqueda)));
            }

            if (filtros.SoloActivos.HasValue && filtros.SoloActivos.Value)
                query = query.Where(p => p.Activo);

            // "Solo activos" por sí solo no acota el alcance (casi todo el catálogo): no cuenta como filtro efectivo.
            if (filtros.StockBajo.HasValue && filtros.StockBajo.Value)
            {
                query = query.Where(p => p.StockActual <= p.StockMinimo);
                alcanceAcotado = true;
            }
        }

        // El bloqueo se toma antes de leer los precios sobre los que se calcula: ninguna conversión de moneda se puede
        // intercalar entre la lectura y el guardado. Toda salida sin commit deshace la transacción.
        await using var transaction = await _context.Database.BeginTransactionAsync();
        var referencia = await ReferenciaMonetaria.BloquearYLeerAsync(_context);

        var productos = await query.ToListAsync();
        if (!productos.Any())
        {
            return new ResultadoAplicacionPrecios
            {
                Exitoso = false,
                Mensaje = "No se encontraron productos para aplicar el cambio."
            };
        }

        // B5: un ajuste "filtrados" sin ningún filtro efectivo equivale a todo el catálogo. Solo se acepta con
        // confirmación explícita y la cantidad exacta que el servidor calcula. Siempre, si el cliente informó
        // la cantidad que vio, debe coincidir: ante cualquier diferencia no se modifica nada.
        if (alcance == "filtrados" && !alcanceAcotado)
        {
            if (!model.ConfirmarTodoElCatalogo || model.CantidadEsperada != productos.Count)
            {
                _logger.LogWarning(
                    "Ajuste de precios rechazado: alcance filtrados sin filtro efectivo alcanzaría {Cantidad} productos (confirmado: {Confirmado}, esperado: {Esperada}) por {User}",
                    productos.Count, model.ConfirmarTodoElCatalogo, model.CantidadEsperada, GetCurrentUser());
                return new ResultadoAplicacionPrecios
                {
                    Exitoso = false,
                    Mensaje = $"El ajuste no tiene ningún filtro efectivo y alcanzaría todo el catálogo ({productos.Count} productos). " +
                              "Elegí al menos un filtro o confirmá explícitamente el alcance total indicando la cantidad de productos.",
                    ProductosEnAlcance = productos.Count
                };
            }
        }
        else if (model.CantidadEsperada.HasValue && model.CantidadEsperada.Value != productos.Count)
        {
            _logger.LogWarning(
                "Ajuste de precios rechazado: se esperaban {Esperada} productos y el alcance real es {Real} (usuario {User})",
                model.CantidadEsperada, productos.Count, GetCurrentUser());
            return new ResultadoAplicacionPrecios
            {
                Exitoso = false,
                Mensaje = $"El alcance cambió: se esperaban {model.CantidadEsperada} productos y ahora son {productos.Count}. Revisá la vista previa y volvé a intentar.",
                ProductosEnAlcance = productos.Count
            };
        }

        int? listaPrecioIdObjetivo = null;
        if (model.ListaPrecioId.HasValue && model.ListaPrecioId.Value > 0)
        {
            var lista = await _context.ListasPrecios
                .AsNoTracking()
                .FirstOrDefaultAsync(l => l.Id == model.ListaPrecioId.Value && !l.IsDeleted && l.Activa);

            if (lista == null)
            {
                return new ResultadoAplicacionPrecios
                {
                    Exitoso = false,
                    Mensaje = "La lista de precios seleccionada no existe o no está activa."
                };
            }

            listaPrecioIdObjetivo = lista.Id;
        }

        var productosIds = productos.Select(p => p.Id).ToList();
        var preciosListaVigentes = new Dictionary<int, ProductoPrecioLista>();
        if (listaPrecioIdObjetivo.HasValue)
        {
            var ahoraLista = DateTime.UtcNow;
            var vigentes = await _context.ProductosPrecios
                .Where(p => !p.IsDeleted
                            && p.EsVigente
                            && p.ListaId == listaPrecioIdObjetivo.Value
                            && productosIds.Contains(p.ProductoId)
                            && p.VigenciaDesde <= ahoraLista
                            && (p.VigenciaHasta == null || p.VigenciaHasta >= ahoraLista))
                .OrderByDescending(p => p.VigenciaDesde)
                .ToListAsync();

            preciosListaVigentes = vigentes
                .GroupBy(p => p.ProductoId)
                .Select(g => g.First())
                .ToDictionary(p => p.ProductoId, p => p);
        }

        var usuario = GetCurrentUser();
        var now = DateTime.UtcNow;
        var historicos = new List<PrecioHistorico>();
        var porcentaje = model.ValorPorcentaje;
        var nuevosPreciosLista = new List<ProductoPrecioLista>();
        var cambios = new List<(Producto producto, decimal anterior, decimal nuevo, ProductoPrecioLista? precioListaAnterior)>();

        foreach (var producto in productos)
        {
            var precioListaAnterior = listaPrecioIdObjetivo.HasValue && preciosListaVigentes.TryGetValue(producto.Id, out var pl)
                ? pl
                : null;

            var precioVentaAnterior = precioListaAnterior?.Precio ?? producto.PrecioVenta;
            var precioVentaNuevo = CalcularPrecioBase(precioVentaAnterior, model.TipoCambio, porcentaje, model.Redondeo);

            if (precioVentaNuevo <= 0)
            {
                // Cero o negativo (un -100 %, un valor que iguala el precio o un redondeo a cero): nunca se publica.
                return new ResultadoAplicacionPrecios
                {
                    Exitoso = false,
                    Mensaje = $"El cambio genera precios en cero o negativos (Producto {producto.Codigo})."
                };
            }

            // VALID-L3: un porcentaje absurdo (p. ej. +2.000.000 %) produciría un precio por encima del tope de monto del ERP.
            if (precioVentaNuevo > Validation.MontoArgentinoAttribute.Maximo)
            {
                return new ResultadoAplicacionPrecios
                {
                    Exitoso = false,
                    Mensaje = $"El cambio genera precios mayores a {Validation.MontoArgentinoAttribute.Maximo:N0} (Producto {producto.Codigo})."
                };
            }

            if (precioVentaNuevo == precioVentaAnterior)
                continue;

            cambios.Add((producto, precioVentaAnterior, precioVentaNuevo, precioListaAnterior));
        }

        if (!cambios.Any())
        {
            return new ResultadoAplicacionPrecios
            {
                Exitoso = false,
                Mensaje = "No hubo cambios para aplicar."
            };
        }

        // El catálogo muestra ValorPorcentaje como "último cambio %". Con monto fijo o redondeo el % real
        // difiere por producto: se registra el promedio efectivo para no mostrar un monto como si fuera %.
        if (EsMontoFijo(model.TipoCambio) || NormalizarRedondeo(model.Redondeo) != "none")
        {
            var efectivos = cambios
                .Where(c => c.anterior > 0)
                .Select(c => (c.nuevo - c.anterior) / c.anterior * 100m)
                .ToList();
            porcentaje = efectivos.Count > 0
                ? Math.Round(efectivos.Average(), 2, MidpointRounding.AwayFromZero)
                : 0m;
        }

        var descripcionAlcance = cambios.Count == 1 ? "1 producto" : $"{cambios.Count} productos";
        var motivoFinal = string.IsNullOrWhiteSpace(model.Motivo)
            ? $"Actualización de precio ({descripcionAlcance})"
            : model.Motivo.Trim();

        var evento = new CambioPrecioEvento
        {
            Fecha = now,
            Usuario = usuario,
            Alcance = cambios.Count == 1 ? "individual" : alcance,
            ValorPorcentaje = porcentaje,
            Motivo = motivoFinal,
            FiltrosJson = alcance == "filtrados" ? model.FiltrosJson : null,
            CantidadProductos = cambios.Count,
            CreatedAt = now,
            CreatedBy = usuario
        };

        var detalles = cambios.Select(cambio => new CambioPrecioDetalle
        {
            ProductoId = cambio.producto.Id,
            PrecioAnterior = cambio.anterior,
            PrecioNuevo = cambio.nuevo,
            CreatedAt = now,
            CreatedBy = usuario
        }).ToList();

        evento.Detalles = detalles;
        evento.ListaPrecioId = listaPrecioIdObjetivo;

        foreach (var (cambio, detalle) in cambios.Zip(detalles))
        {
            // Referencias en USD (null en modo pesos), tomadas antes de modificar el producto.
            var baseAnteriorUsd = cambio.producto.PrecioVentaUsd;
            var anteriorUsd = cambio.precioListaAnterior != null ? cambio.precioListaAnterior.PrecioUsd : baseAnteriorUsd;
            var nuevoUsd = referencia.Usd(cambio.nuevo);

            detalle.PrecioAnteriorUsd = anteriorUsd;
            detalle.PrecioNuevoUsd = nuevoUsd;
            detalle.PrecioBaseAnteriorUsd = baseAnteriorUsd;
            detalle.ListaPrecioAnteriorUsd = cambio.precioListaAnterior?.PrecioUsd;
            detalle.ListaCostoAnteriorUsd = cambio.precioListaAnterior?.CostoUsd;

            // N-04: un cambio sobre una lista cambia solo la fila de esa lista. El precio base y su historial quedan como estaban
            // (antes el base también tomaba el precio nuevo de la lista).
            if (!listaPrecioIdObjetivo.HasValue)
            {
                cambio.producto.PrecioVenta = cambio.nuevo;
                cambio.producto.PrecioVentaUsd = nuevoUsd;
                cambio.producto.UpdatedAt = now;
                cambio.producto.UpdatedBy = usuario;

                historicos.Add(new PrecioHistorico
                {
                    ProductoId = cambio.producto.Id,
                    PrecioCompraAnterior = cambio.producto.PrecioCompra,
                    PrecioCompraNuevo = cambio.producto.PrecioCompra,
                    PrecioVentaAnterior = cambio.anterior,
                    PrecioVentaNuevo = cambio.nuevo,
                    PrecioCompraAnteriorUsd = cambio.producto.PrecioCompraUsd,
                    PrecioCompraNuevoUsd = cambio.producto.PrecioCompraUsd,
                    PrecioVentaAnteriorUsd = anteriorUsd,
                    PrecioVentaNuevoUsd = nuevoUsd,
                    MotivoCambio = motivoFinal,
                    FechaCambio = now,
                    UsuarioModificacion = usuario,
                    PuedeRevertirse = true,
                    CreatedAt = now,
                    CreatedBy = usuario
                });
            }
            else
            {
                if (cambio.precioListaAnterior != null)
                {
                    cambio.precioListaAnterior.EsVigente = false;
                    cambio.precioListaAnterior.VigenciaHasta = now;
                    cambio.precioListaAnterior.UpdatedAt = now;
                    cambio.precioListaAnterior.UpdatedBy = usuario;
                }

                var nuevoPrecioLista = new ProductoPrecioLista
                {
                    ProductoId = cambio.producto.Id,
                    ListaId = listaPrecioIdObjetivo.Value,
                    VigenciaDesde = now,
                    Costo = cambio.producto.PrecioCompra,
                    Precio = cambio.nuevo,
                    CostoUsd = referencia.Dolarizado ? cambio.producto.PrecioCompraUsd : null,
                    PrecioUsd = nuevoUsd,
                    MargenPorcentaje = cambio.producto.PrecioCompra > 0
                        ? Math.Round(((cambio.nuevo - cambio.producto.PrecioCompra) / cambio.producto.PrecioCompra) * 100m, 2)
                        : 0,
                    MargenValor = Math.Round(cambio.nuevo - cambio.producto.PrecioCompra, 2),
                    EsManual = true,
                    EsVigente = true,
                    CreadoPor = usuario,
                    Notas = motivoFinal,
                    CreatedAt = now,
                    CreatedBy = usuario
                };

                nuevosPreciosLista.Add(nuevoPrecioLista);
            }
        }

        try
        {
            _context.CambioPrecioEventos.Add(evento);
            _context.PreciosHistoricos.AddRange(historicos);
            if (nuevosPreciosLista.Count > 0)
            {
                _context.ProductosPrecios.AddRange(nuevosPreciosLista);
            }
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (DbUpdateException ex) when (EsViolacionIndicePrecioVigente(ex))
        {
            // Otro precio (manual o de lote) quedó vigente entre la lectura y el alta: conflicto esperado, no un error del servidor.
            await transaction.RollbackAsync();
            _logger.LogWarning(ex, "Conflicto de precio vigente al aplicar cambio directo de precio.");
            return new ResultadoAplicacionPrecios { Exitoso = false, Mensaje = MensajeConflictoCambioDirecto };
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            _logger.LogError(ex, "Error al aplicar cambio directo de precio.");
            throw;
        }

        _logger.LogInformation(
            "Cambio directo aplicado: {Count} productos por {User}",
            cambios.Count, usuario);

        // B8: venta por debajo del costo = advertencia no bloqueante (misma política que la simulación y el batch).
        var bajoCosto = cambios.Where(c => c.nuevo < c.producto.PrecioCompra).ToList();
        var advertencias = new List<string>();
        var mensajeExito = $"Se actualizaron {cambios.Count} productos correctamente.";
        if (bajoCosto.Count > 0)
        {
            var codigos = string.Join(", ", bajoCosto.Take(5).Select(c => c.producto.Codigo));
            var resto = bajoCosto.Count > 5 ? $" y {bajoCosto.Count - 5} más" : string.Empty;
            var aviso = $"{bajoCosto.Count} producto(s) quedaron con precio de venta por debajo del costo ({codigos}{resto}).";
            advertencias.Add(aviso);
            mensajeExito += " Atención: " + aviso;
        }

        return new ResultadoAplicacionPrecios
        {
            Exitoso = true,
            Mensaje = mensajeExito,
            ProductosActualizados = cambios.Count,
            ProductosEnAlcance = productos.Count,
            Advertencias = advertencias,
            FechaAplicacion = now,
            CambioPrecioEventoId = evento.Id
        };
    }

    public async Task<List<CambioPrecioEvento>> GetCambioPrecioEventosAsync(int take = 200)
    {
        return await _context.CambioPrecioEventos
            .Where(e => !e.IsDeleted)
            .AsNoTracking()
            .OrderByDescending(e => e.Fecha)
            .Take(take)
            .ToListAsync();
    }

    public async Task<List<CambioPrecioDetalle>> GetCambiosPrecioProductoAsync(int productoId, int take = 50)
    {
        return await _context.CambioPrecioDetalles
            .AsNoTracking()
            .Where(d => !d.IsDeleted
                        && d.ProductoId == productoId
                        && d.Evento != null
                        && !d.Evento.IsDeleted)
            .Include(d => d.Evento)
            .OrderByDescending(d => d.Evento.Fecha)
            .Take(take)
            .ToListAsync();
    }

    public async Task<Dictionary<int, UltimoCambioProductoResumen>> GetUltimoCambioPorProductosAsync(IEnumerable<int> productoIds)
    {
        var ids = productoIds?.Distinct().ToList() ?? new List<int>();
        if (!ids.Any())
        {
            return new Dictionary<int, UltimoCambioProductoResumen>();
        }

        var detalles = await _context.CambioPrecioDetalles
            .AsNoTracking()
            .Where(d => !d.IsDeleted
                        && ids.Contains(d.ProductoId)
                        && d.Evento != null
                        && !d.Evento.IsDeleted)
            .Include(d => d.Evento)
            .OrderByDescending(d => d.Evento.Fecha)
            .ToListAsync();

        return detalles
            .GroupBy(d => d.ProductoId)
            .Select(g => g.First())
            .ToDictionary(
                d => d.ProductoId,
                d => new UltimoCambioProductoResumen
                {
                    EventoId = d.EventoId,
                    ProductoId = d.ProductoId,
                    Fecha = d.Evento.Fecha,
                    Usuario = d.Evento.Usuario,
                    ValorPorcentaje = d.Evento.ValorPorcentaje,
                    Revertido = d.Evento.RevertidoEn.HasValue,
                    EsReversion = string.Equals(d.Evento.Alcance, "reversion", StringComparison.OrdinalIgnoreCase)
                });
    }

    public async Task<CambioPrecioEvento?> GetCambioPrecioEventoAsync(int eventoId)
    {
        return await _context.CambioPrecioEventos
            .Where(e => !e.IsDeleted)
            .Include(e => e.Detalles)
            .ThenInclude(d => d.Producto)
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == eventoId);
    }

    public async Task<(bool Exitoso, string Mensaje, int? EventoReversionId)> RevertirCambioPrecioEventoAsync(int eventoId)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync();
        var referencia = await ReferenciaMonetaria.BloquearYLeerAsync(_context);

        var evento = await _context.CambioPrecioEventos
            .Where(e => !e.IsDeleted)
            .Include(e => e.Detalles)
            .FirstOrDefaultAsync(e => e.Id == eventoId);

        if (evento == null)
            return (false, "Evento no encontrado.", null);

        if (evento.RevertidoEn.HasValue)
            return (false, "El evento ya fue revertido.", null);

        if (string.Equals(evento.Alcance, "reversion", StringComparison.OrdinalIgnoreCase))
            return (false, "No se puede revertir un evento de reversion.", null);

        // T5 / Q-11: una planilla de precios también cambió costos. Se deshace desde la planilla, que vuelve los dos atrás.
        if (string.Equals(evento.Alcance, AlcancePlanilla, StringComparison.OrdinalIgnoreCase))
            return (false, MensajeEventoDePlanilla, null);

        if (evento.Detalles == null || evento.Detalles.Count == 0)
            return (false, "El evento no tiene detalles para revertir.", null);

        if (!referencia.EsDeEstePeriodo(evento.EpocaMonetaria))
            return (false, MensajeOtroPeriodo, null);

        var productoIds = evento.Detalles.Select(d => d.ProductoId).Distinct().ToList();
        var productos = await _context.Productos
            .Where(p => productoIds.Contains(p.Id) && !p.IsDeleted)
            .ToListAsync();

        var faltantes = productoIds.Except(productos.Select(p => p.Id)).ToList();
        if (faltantes.Count > 0)
            return (false, "No se encontraron todos los productos para revertir.", null);

        // N-04: un cambio sobre una lista cambió solo esa lista y no dejó historial del precio base. Un evento sobre una lista
        // anterior a la corrección también pisó el precio base (y dejó su historial en el instante del evento): ese se sigue
        // deshaciendo entero, base y lista.
        var cambiaLista = evento.ListaPrecioId.HasValue;
        var cambiaBase = !cambiaLista || await _context.PreciosHistoricos.AnyAsync(h =>
            !h.IsDeleted && h.FechaCambio == evento.Fecha && h.MotivoCambio == evento.Motivo && productoIds.Contains(h.ProductoId));

        // En pesos ese evento viejo no guardó el precio base anterior (el detalle y el historial tienen el de la lista): deshacerlo
        // copiaría el precio de la lista al base. Se bloquea entero; en dólares el detalle sí lo guardó y se deshace como siempre.
        if (cambiaLista && cambiaBase && !referencia.Dolarizado)
            return (false, MensajeEventoListaSinBase, null);

        // B6: solo se revierte si nadie tocó el precio desde el evento (precio actual == PrecioNuevo del detalle).
        // Con un cambio posterior la reversión pisaría un precio vigente: se bloquea el evento completo, sin
        // escribir nada y sin marcarlo como revertido. (Revertir parcial o "forzar" son decisiones de negocio
        // pendientes y no se implementan.)
        // En modo dolarizado se compara la referencia en USD: una revaluación cambia los pesos sin que nadie haya
        // tocado el precio.
        var conflictos = evento.Detalles
            .Where(_ => cambiaBase)
            .Select(d => (Detalle: d, Producto: productos.First(p => p.Id == d.ProductoId)))
            .Where(x => referencia.Dolarizado
                ? x.Producto.PrecioVentaUsd != x.Detalle.PrecioNuevoUsd
                : x.Producto.PrecioVenta != x.Detalle.PrecioNuevo)
            .ToList();

        if (conflictos.Count > 0)
        {
            var resumen = string.Join("; ", conflictos.Take(5).Select(x =>
                $"{x.Producto.Codigo}: precio actual {x.Producto.PrecioVenta:0.##}, esperado {x.Detalle.PrecioNuevo:0.##}"));
            var resto = conflictos.Count > 5 ? $" y {conflictos.Count - 5} más" : string.Empty;

            _logger.LogWarning(
                "Reversión del evento {EventoId} rechazada por {User}: {Cantidad} producto(s) cambiaron de precio después del evento ({Resumen}{Resto})",
                eventoId, GetCurrentUser(), conflictos.Count, resumen, resto);

            return (false,
                $"No se puede revertir: {conflictos.Count} producto(s) cambiaron de precio después de este evento ({resumen}{resto}). " +
                "Revertir pisaría un precio vigente. Corregí esos productos manualmente.",
                null);
        }

        var usuario = GetCurrentUser();
        var now = DateTime.UtcNow;
        var historicos = new List<PrecioHistorico>();

        // Cambio sobre una lista: se restaura la lista, en pesos y en dólares (N-04: antes, en pesos, la fila quedaba), y solo si
        // su precio vigente sigue siendo exactamente el que creó el evento.
        var filasDeLista = new Dictionary<int, ProductoPrecioLista>();
        var filasAnteriores = new Dictionary<int, ProductoPrecioLista>();
        if (evento.ListaPrecioId is { } listaId)
        {
            var vigentes = await _context.ProductosPrecios
                .Where(p => !p.IsDeleted && p.EsVigente && p.ListaId == listaId && productoIds.Contains(p.ProductoId))
                .ToListAsync();

            foreach (var detalle in evento.Detalles)
            {
                var fila = vigentes.FirstOrDefault(p => p.ProductoId == detalle.ProductoId);
                var sigueIgual = fila != null && fila.VigenciaDesde == evento.Fecha
                    && (referencia.Dolarizado ? fila.PrecioUsd == detalle.PrecioNuevoUsd : fila.Precio == detalle.PrecioNuevo);
                if (!sigueIgual)
                    return (false, "No se puede revertir: el precio de la lista cambió después de este evento.", null);
                filasDeLista[detalle.ProductoId] = fila!;
            }

            // En pesos vuelve la fila que el evento cerró (misma lista, cerrada en el instante del evento). Sin ella el producto
            // no estaba en la lista: se cierra la del evento y rige otra vez el precio base. En dólares el detalle guarda la
            // referencia anterior de la lista; de la fila cerrada se toma solo su lote (BatchId), si es el mismo precio.
            var cerradas = await _context.ProductosPrecios.AsNoTracking()
                .Where(p => !p.IsDeleted && !p.EsVigente && p.ListaId == listaId && productoIds.Contains(p.ProductoId)
                            && p.VigenciaHasta == evento.Fecha)
                .ToListAsync();
            foreach (var grupo in cerradas.GroupBy(p => p.ProductoId))
                filasAnteriores[grupo.Key] = grupo.OrderByDescending(p => p.VigenciaDesde).First();
        }

        var nuevasFilas = new List<ProductoPrecioLista>();
        var detallesReversion = new List<CambioPrecioDetalle>();

        foreach (var detalle in evento.Detalles)
        {
            var producto = productos.First(p => p.Id == detalle.ProductoId);
            var precioActual = producto.PrecioVenta;
            var actualUsd = producto.PrecioVentaUsd;

            ProductoPrecioLista? filaRestaurada = null;
            if (filasDeLista.TryGetValue(producto.Id, out var filaActual))
            {
                filaActual.EsVigente = false;
                filaActual.VigenciaHasta = now;
                filaActual.UpdatedAt = now;
                filaActual.UpdatedBy = usuario;

                if (referencia.Dolarizado && detalle.ListaPrecioAnteriorUsd is { } precioListaUsd)
                {
                    var costoListaUsd = detalle.ListaCostoAnteriorUsd ?? 0m;
                    var precio = ConversionPrecios.APesos(precioListaUsd, referencia.Compra!.Value);
                    var costo = ConversionPrecios.APesos(costoListaUsd, referencia.Compra.Value);
                    // Como en pesos: vuelve el mismo precio que dejó un lote, conserva su BatchId para que ese lote se pueda deshacer.
                    var loteAnterior = filasAnteriores.TryGetValue(producto.Id, out var cerradaUsd)
                        && cerradaUsd.PrecioUsd == precioListaUsd && cerradaUsd.CostoUsd == costoListaUsd
                        ? cerradaUsd.BatchId
                        : null;
                    filaRestaurada = new ProductoPrecioLista
                    {
                        ProductoId = producto.Id,
                        ListaId = filaActual.ListaId,
                        VigenciaDesde = now,
                        Precio = precio,
                        Costo = costo,
                        PrecioUsd = precioListaUsd,
                        CostoUsd = costoListaUsd,
                        MargenValor = precio - costo,
                        MargenPorcentaje = costo > 0 ? Math.Round((precio - costo) / costo * 100m, 2) : 0,
                        EsManual = true,
                        EsVigente = true,
                        BatchId = loteAnterior,
                        CreadoPor = usuario,
                        Notas = $"Reversion evento #{evento.Id}",
                        CreatedAt = now,
                        CreatedBy = usuario
                    };
                }
                else if (!referencia.Dolarizado && filasAnteriores.TryGetValue(producto.Id, out var anterior))
                {
                    filaRestaurada = new ProductoPrecioLista
                    {
                        ProductoId = producto.Id,
                        ListaId = filaActual.ListaId,
                        VigenciaDesde = now,
                        Precio = anterior.Precio,
                        Costo = anterior.Costo,
                        MargenValor = anterior.MargenValor,
                        MargenPorcentaje = anterior.MargenPorcentaje,
                        EsManual = anterior.EsManual,
                        EsVigente = true,
                        // Vuelve el mismo precio que dejó un lote: conserva su BatchId para que ese lote se pueda deshacer después.
                        BatchId = anterior.BatchId,
                        CreadoPor = usuario,
                        Notas = $"Reversion evento #{evento.Id}",
                        CreatedAt = now,
                        CreatedBy = usuario
                    };
                }

                if (filaRestaurada != null)
                    nuevasFilas.Add(filaRestaurada);
            }

            if (!cambiaBase)
            {
                // N-04: solo la lista. El detalle muestra el precio de la lista antes y después; sin fila anterior, rige el base.
                detallesReversion.Add(new CambioPrecioDetalle
                {
                    ProductoId = producto.Id,
                    PrecioAnterior = filaActual!.Precio,
                    PrecioNuevo = filaRestaurada?.Precio ?? precioActual,
                    PrecioAnteriorUsd = filaActual.PrecioUsd,
                    PrecioNuevoUsd = filaRestaurada != null ? filaRestaurada.PrecioUsd : actualUsd,
                    PrecioBaseAnteriorUsd = actualUsd,
                    CreatedAt = now,
                    CreatedBy = usuario
                });
                continue;
            }

            var restauradoUsd = referencia.Dolarizado
                ? detalle.PrecioBaseAnteriorUsd
                    ?? throw new InvalidOperationException("El evento no guardó la referencia en dólares anterior.")
                : (decimal?)null;
            var precioRevertido = restauradoUsd is { } usd
                ? ConversionPrecios.APesos(usd, referencia.Compra!.Value)
                : detalle.PrecioAnterior;

            detallesReversion.Add(new CambioPrecioDetalle
            {
                ProductoId = producto.Id,
                PrecioAnterior = referencia.Dolarizado ? precioActual : detalle.PrecioNuevo,
                PrecioNuevo = referencia.Dolarizado ? precioRevertido : detalle.PrecioAnterior,
                PrecioAnteriorUsd = actualUsd,
                PrecioNuevoUsd = restauradoUsd,
                PrecioBaseAnteriorUsd = actualUsd,
                CreatedAt = now,
                CreatedBy = usuario
            });

            producto.PrecioVentaUsd = restauradoUsd;
            producto.PrecioVenta = precioRevertido;
            producto.UpdatedAt = now;
            producto.UpdatedBy = usuario;

            historicos.Add(new PrecioHistorico
            {
                ProductoId = producto.Id,
                PrecioCompraAnterior = producto.PrecioCompra,
                PrecioCompraNuevo = producto.PrecioCompra,
                PrecioVentaAnterior = precioActual,
                PrecioVentaNuevo = precioRevertido,
                PrecioCompraAnteriorUsd = producto.PrecioCompraUsd,
                PrecioCompraNuevoUsd = producto.PrecioCompraUsd,
                PrecioVentaAnteriorUsd = actualUsd,
                PrecioVentaNuevoUsd = restauradoUsd,
                MotivoCambio = $"Reversion evento #{evento.Id}",
                FechaCambio = now,
                UsuarioModificacion = usuario,
                PuedeRevertirse = !referencia.Dolarizado,
                CreatedAt = now,
                CreatedBy = usuario
            });
        }

        var eventoReversion = new CambioPrecioEvento
        {
            Fecha = now,
            Usuario = usuario,
            Alcance = "reversion",
            ValorPorcentaje = 0m,
            Motivo = $"Reversion evento #{evento.Id}",
            FiltrosJson = evento.FiltrosJson,
            CantidadProductos = evento.Detalles.Count,
            ListaPrecioId = evento.ListaPrecioId,
            CreatedAt = now,
            CreatedBy = usuario,
            Detalles = detallesReversion
        };

        try
        {
            evento.RevertidoEn = now;
            evento.RevertidoPor = usuario;
            evento.UpdatedAt = now;
            evento.UpdatedBy = usuario;

            // Primero se cierran las filas de lista: la base admite una sola vigente por producto y lista.
            if (filasDeLista.Count > 0)
                await _context.SaveChangesAsync();

            _context.ProductosPrecios.AddRange(nuevasFilas);
            _context.CambioPrecioEventos.Add(eventoReversion);
            _context.PreciosHistoricos.AddRange(historicos);
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (DbUpdateConcurrencyException ex)
        {
            // Otro proceso modificó un producto entre la lectura y la escritura (RowVersion): no se pisa.
            await transaction.RollbackAsync();
            _logger.LogWarning(ex, "Conflicto de concurrencia al revertir el evento {EventoId}.", eventoId);
            return (false, "Un producto del evento fue modificado mientras se revertía. No se aplicó ningún cambio: revisá los precios e intentá nuevamente.", null);
        }
        catch (DbUpdateException ex) when (EsViolacionIndicePrecioVigente(ex))
        {
            // Otro precio de la lista quedó vigente entre la lectura y el alta de la fila restaurada.
            await transaction.RollbackAsync();
            _logger.LogWarning(ex, "Conflicto de precio vigente al revertir el evento {EventoId}.", eventoId);
            return (false, "Un precio de la lista cambió mientras se revertía. No se aplicó ningún cambio: revisá los precios e intentá nuevamente.", null);
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            _logger.LogError(ex, "Error al revertir evento de cambio directo {EventoId}.", eventoId);
            return (false, "Error al revertir el evento.", null);
        }

        return (true, "Cambio revertido correctamente.", eventoReversion.Id);
    }

    #region Planillas de precios (T5)

    /// <summary>Alcance del <see cref="CambioPrecioEvento"/> de una planilla de precios de productos (PLA-001).</summary>
    internal const string AlcancePlanilla = "planilla";

    /// <summary>D5: con la dolarización activa los precios se cambian en dólares; la planilla de precios en pesos no se usa.</summary>
    internal const string MensajePlanillaDolarizada =
        "Con la dolarización activa los precios se cambian en dólares, en «Precios en dólares»: la planilla de precios en pesos no se puede usar.";

    internal const string MensajeEventoDePlanilla =
        "Este cambio se hizo con una planilla de precios, que también cambia costos: deshacelo desde esa planilla " +
        "(Inventario › Productos › Importar / Exportar › Importar precios, «Tus últimas planillas»), así vuelven atrás el precio y el costo.";

    internal const string MensajePlanillaYaUsada = "Esta planilla ya se aplicó o se descartó.";

    /// <summary>El motivo del evento y del historial de una planilla: también los vincula para deshacerla.</summary>
    private static string MotivoPlanilla(int importacionLoteId) => $"Planilla de precios #{importacionLoteId}";

    internal static string FiltrosPlanilla(int importacionLoteId) => $"{{\"importacionLoteId\":{importacionLoteId}}}";

    /// <summary>Envío, percepciones y otros costos de compra: el costo real (<see cref="Producto.PrecioCompra"/>) los incluye.</summary>
    internal static decimal GastosDeCompra(Producto producto) =>
        producto.CostoEnvio + producto.PercepcionesCompra + producto.OtrosCostosCompra;

    /// <summary>
    /// Q-11.1 y las reglas del formulario del producto: el importe no se redondea (más de 2 decimales es un error) y no supera el
    /// tope de montos del ERP. El precio tiene que ser mayor que cero; el costo con IVA puede ser cero.
    /// </summary>
    internal static string? ProblemaDeImportePlanilla(decimal valor, bool esPrecio)
    {
        if (decimal.Round(valor, 2) != valor)
            return "tiene más de 2 decimales: escribilo con 2 como máximo (no se redondea).";
        if (esPrecio ? valor <= 0 : valor < 0)
            return esPrecio ? "el precio tiene que ser mayor que cero." : "el costo no puede ser negativo.";
        if (valor > Validation.MontoArgentinoAttribute.Maximo)
            return $"no puede superar {Validation.MontoArgentinoAttribute.Maximo:N0}.";
        return null;
    }

    /// <summary>La misma regla que el formulario (ProductoController.ResolverCostoReal): el costo real tiene el tope de montos.</summary>
    internal static string? ProblemaDeCostoRealPlanilla(decimal compraConIva, decimal gastos) =>
        compraConIva + gastos > Validation.MontoArgentinoAttribute.Maximo
            ? "el costo real (costo con IVA, envío, percepciones y otros costos) no puede superar "
              + Validation.MontoArgentinoAttribute.Maximo.ToString("N0", System.Globalization.CultureInfo.GetCultureInfo("es-AR")) + "."
            : null;

    /// <summary>Margen sobre el costo, dentro de lo que guardan las columnas de margen (5,2), como en Referencia de precios.</summary>
    private static decimal? MargenPlanilla(decimal precio, decimal costo) =>
        costo > 0 ? Math.Clamp(Math.Round((precio - costo) / costo * 100m, 2), -999.99m, 999.99m) : null;

    private static decimal PorcentajePlanilla(decimal anterior, decimal nuevo) =>
        anterior > 0 ? Math.Clamp(Math.Round((nuevo - anterior) / anterior * 100m, 2), -999.99m, 999.99m) : 0m;

    public async Task<ResultadoAplicacionPrecios> AplicarPreciosPorPlanillaAsync(
        int importacionLoteId, IReadOnlyList<CambioPrecioPlanilla> cambios)
    {
        if (cambios == null || cambios.Count == 0)
            return FallaPlanilla("La planilla no trae costos ni precios para cambiar.");
        if (cambios.Select(c => c.ProductoId).Distinct().Count() != cambios.Count)
            return FallaPlanilla("La planilla trae un producto más de una vez.");
        foreach (var c in cambios)
        {
            if (c.CompraConIvaNueva == null && c.PrecioNuevo == null)
                return FallaPlanilla($"{c.Codigo}: la fila no cambia el costo ni el precio.");
            var problema = (c.CompraConIvaNueva is { } compra
                               ? ProblemaDeImportePlanilla(compra, esPrecio: false) ?? ProblemaDeCostoRealPlanilla(compra, c.GastosAnteriores)
                               : null)
                           ?? (c.PrecioNuevo is { } precio ? ProblemaDeImportePlanilla(precio, esPrecio: true) : null);
            if (problema != null)
                return FallaPlanilla($"{c.Codigo}: {problema}");
        }

        var usuario = GetCurrentUser();
        var now = DateTime.UtcNow;

        // Primero el bloqueo de precios (el mismo orden que cualquier cambio de precios) y después la vista previa. Toda salida
        // sin commit deshace la transacción: la vista previa vuelve a quedar pendiente y ningún producto cambia.
        await using var transaction = await _context.Database.BeginTransactionAsync();
        var referencia = await ReferenciaMonetaria.BloquearYLeerAsync(_context);
        if (referencia.Dolarizado)
            return FallaPlanilla(MensajePlanillaDolarizada);

        // Una sola vez: la vista previa pasa de Simulado a Aplicado dentro de esta transacción. Un segundo «Aplicar» simultáneo
        // espera el bloqueo de esa fila y, cuando el primero confirma, ya no la encuentra pendiente.
        var tomada = await _context.ImportacionLotes
            .Where(l => l.Id == importacionLoteId && l.Tipo == TipoImportacionLote.Precios && l.Estado == EstadoImportacionLote.Simulado)
            .ExecuteUpdateAsync(s => s
                .SetProperty(l => l.Estado, EstadoImportacionLote.Aplicado)
                .SetProperty(l => l.Fin, now));
        if (tomada == 0)
            return FallaPlanilla(MensajePlanillaYaUsada);

        var ids = cambios.Select(c => c.ProductoId).ToList();
        var productos = await _context.Productos
            .Where(p => ids.Contains(p.Id) && !p.IsDeleted)
            .ToDictionaryAsync(p => p.Id);

        var faltantes = cambios.Where(c => !productos.ContainsKey(c.ProductoId)).ToList();
        if (faltantes.Count > 0)
            return FallaPlanilla(
                $"{faltantes.Count} producto(s) de la planilla ya no existen (por ejemplo {faltantes[0].Codigo}). " +
                "No se cambió nada: descargá la planilla de nuevo.");

        // Todo o nada: cada producto tiene que seguir como en la vista previa (costo real, gastos y precio).
        var distintos = cambios.Where(c =>
        {
            var p = productos[c.ProductoId];
            return p.PrecioCompra != c.CostoAnterior || GastosDeCompra(p) != c.GastosAnteriores || p.PrecioVenta != c.PrecioAnterior;
        }).ToList();
        if (distintos.Count > 0)
        {
            _logger.LogWarning(
                "Planilla de precios {LoteId} rechazada por {User}: {Cantidad} producto(s) cambiaron desde la vista previa",
                importacionLoteId, usuario, distintos.Count);
            return FallaPlanilla(
                $"{distintos.Count} producto(s) cambiaron de costo o de precio desde la vista previa (por ejemplo {distintos[0].Codigo}). " +
                "No se cambió nada: descargá la planilla de nuevo.");
        }

        var motivo = MotivoPlanilla(importacionLoteId);
        var detalles = new List<CambioPrecioDetalle>();
        var historicos = new List<PrecioHistorico>();
        var porcentajes = new List<decimal>();
        foreach (var c in cambios)
        {
            var p = productos[c.ProductoId];
            var costoNuevo = c.CompraConIvaNueva is { } compra ? compra + c.GastosAnteriores : p.PrecioCompra;
            var precioNuevo = c.PrecioNuevo ?? p.PrecioVenta;
            if (costoNuevo == p.PrecioCompra && precioNuevo == p.PrecioVenta)
                continue;

            if (precioNuevo != p.PrecioVenta)
            {
                detalles.Add(new CambioPrecioDetalle
                {
                    ProductoId = p.Id,
                    PrecioAnterior = p.PrecioVenta,
                    PrecioNuevo = precioNuevo,
                    CreatedAt = now,
                    CreatedBy = usuario
                });
                if (p.PrecioVenta > 0)
                    porcentajes.Add((precioNuevo - p.PrecioVenta) / p.PrecioVenta * 100m);
            }

            // El historial guarda costo y precio, antes y después: es lo que usa «Deshacer». No se revierte fila por fila
            // (volvería solo una parte de la planilla).
            historicos.Add(new PrecioHistorico
            {
                ProductoId = p.Id,
                PrecioCompraAnterior = p.PrecioCompra,
                PrecioCompraNuevo = costoNuevo,
                PrecioVentaAnterior = p.PrecioVenta,
                PrecioVentaNuevo = precioNuevo,
                MotivoCambio = motivo,
                FechaCambio = now,
                UsuarioModificacion = usuario,
                PuedeRevertirse = false,
                CreatedAt = now,
                CreatedBy = usuario
            });

            p.PrecioCompra = costoNuevo;
            p.PrecioVenta = precioNuevo;
            p.UpdatedAt = now;
            p.UpdatedBy = usuario;
        }

        if (historicos.Count == 0)
            return FallaPlanilla("La planilla no cambia ningún costo ni precio.");

        var evento = new CambioPrecioEvento
        {
            Fecha = now,
            Usuario = usuario,
            Alcance = AlcancePlanilla,
            ValorPorcentaje = porcentajes.Count > 0 ? Math.Round(porcentajes.Average(), 2, MidpointRounding.AwayFromZero) : 0m,
            Motivo = motivo,
            FiltrosJson = FiltrosPlanilla(importacionLoteId),
            CantidadProductos = historicos.Count,
            CreatedAt = now,
            CreatedBy = usuario,
            Detalles = detalles
        };

        try
        {
            _context.CambioPrecioEventos.Add(evento);
            _context.PreciosHistoricos.AddRange(historicos);
            await _context.SaveChangesAsync();

            var aplicados = historicos.Select(h => h.ProductoId).ToList();
            await _context.ImportacionLoteItems
                .Where(i => i.ImportacionLoteId == importacionLoteId && i.Accion == AccionImportacionItem.Modificar
                            && i.EntidadId != null && aplicados.Contains(i.EntidadId.Value))
                .ExecuteUpdateAsync(s => s.SetProperty(i => i.Aplicado, true));
            await _context.ImportacionLotes
                .Where(l => l.Id == importacionLoteId)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(l => l.Modificados, historicos.Count)
                    .SetProperty(l => l.Resumen, $"Evento de precios #{evento.Id}"));
            await transaction.CommitAsync();
        }
        catch (DbUpdateConcurrencyException ex)
        {
            await transaction.RollbackAsync();
            _context.ChangeTracker.Clear();
            _logger.LogWarning(ex, "Conflicto de concurrencia al aplicar la planilla de precios {LoteId}.", importacionLoteId);
            return FallaPlanilla("Un producto de la planilla cambió mientras se aplicaba. No se cambió nada: descargá la planilla de nuevo.");
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            _context.ChangeTracker.Clear();
            _logger.LogError(ex, "Error al aplicar la planilla de precios {LoteId}.", importacionLoteId);
            throw;
        }

        _logger.LogInformation(
            "Planilla de precios {LoteId} aplicada por {User}: {Cantidad} producto(s), evento {EventoId}",
            importacionLoteId, usuario, historicos.Count, evento.Id);

        var bajoCosto = productos.Values.Where(p => p.PrecioVenta < p.PrecioCompra && historicos.Any(h => h.ProductoId == p.Id)).ToList();
        var advertencias = bajoCosto.Count > 0
            ? new List<string>
            {
                $"{bajoCosto.Count} producto(s) quedaron con precio de venta por debajo del costo " +
                $"({string.Join(", ", bajoCosto.Take(5).Select(p => p.Codigo))}{(bajoCosto.Count > 5 ? $" y {bajoCosto.Count - 5} más" : string.Empty)})."
            }
            : new List<string>();

        return new ResultadoAplicacionPrecios
        {
            Exitoso = true,
            Mensaje = $"Se cambiaron {historicos.Count} producto(s).",
            ProductosActualizados = historicos.Count,
            ProductosEnAlcance = cambios.Count,
            Advertencias = advertencias,
            FechaAplicacion = now,
            CambioPrecioEventoId = evento.Id
        };

        // Lo que quedó en el contexto no puede colarse en otro guardado de la misma petición (por ejemplo, la auditoría).
        ResultadoAplicacionPrecios FallaPlanilla(string mensaje)
        {
            _context.ChangeTracker.Clear();
            return new ResultadoAplicacionPrecios { Exitoso = false, Mensaje = mensaje };
        }
    }

    public async Task<(bool Exitoso, string Mensaje)> DeshacerPreciosPorPlanillaAsync(int importacionLoteId)
    {
        var usuario = GetCurrentUser();
        var now = DateTime.UtcNow;

        await using var transaction = await _context.Database.BeginTransactionAsync();
        var referencia = await ReferenciaMonetaria.BloquearYLeerAsync(_context);
        if (referencia.Dolarizado)
            return Falla(MensajePlanillaDolarizada);

        var filtros = FiltrosPlanilla(importacionLoteId);
        var evento = await _context.CambioPrecioEventos.AsNoTracking()
            .Where(e => !e.IsDeleted && e.Alcance == AlcancePlanilla && e.FiltrosJson == filtros)
            .OrderBy(e => e.Id)
            .FirstOrDefaultAsync();
        if (evento == null)
            return Falla("Esta planilla no se aplicó: no hay nada para deshacer.");
        if (evento.RevertidoEn.HasValue)
            return Falla("Esta planilla ya se deshizo.");
        if (!referencia.EsDeEstePeriodo(evento.EpocaMonetaria))
            return Falla(MensajeOtroPeriodo);

        // Una sola vez: el evento se marca como deshecho dentro de la transacción; un segundo «Deshacer» simultáneo espera esa
        // fila y después ya no lo encuentra pendiente.
        var tomado = await _context.CambioPrecioEventos
            .Where(e => e.Id == evento.Id && e.RevertidoEn == null)
            .ExecuteUpdateAsync(s => s
                .SetProperty(e => e.RevertidoEn, now)
                .SetProperty(e => e.RevertidoPor, usuario)
                .SetProperty(e => e.UpdatedAt, now)
                .SetProperty(e => e.UpdatedBy, usuario));
        if (tomado == 0)
            return Falla("Esta planilla ya se deshizo.");

        var historicos = await _context.PreciosHistoricos.AsNoTracking()
            .Where(h => !h.IsDeleted && h.FechaCambio == evento.Fecha && h.MotivoCambio == evento.Motivo)
            .ToListAsync();
        if (historicos.Count == 0 || historicos.Count != evento.CantidadProductos
            || historicos.Select(h => h.ProductoId).Distinct().Count() != historicos.Count)
            return Falla("No se encontró todo lo que cambió la planilla: no se puede deshacer. Corregí los precios a mano.");

        var ids = historicos.Select(h => h.ProductoId).ToList();
        var productos = await _context.Productos
            .Where(p => ids.Contains(p.Id) && !p.IsDeleted)
            .ToDictionaryAsync(p => p.Id);
        if (productos.Count != ids.Count)
            return Falla("Algún producto de la planilla ya no existe: no se puede deshacer. Corregí los precios a mano.");

        // Q-11.2: solo si nadie tocó el costo ni el precio de ningún producto desde la planilla. Con un cambio posterior, deshacer
        // pisaría un valor vigente: se rechaza entera, sin escribir nada (no hay deshacer parcial ni forzado).
        // Cuenta tanto el valor de hoy como cualquier historial posterior (un cambio que después volvió al mismo importe).
        var conHistorialPosterior = (await _context.PreciosHistoricos.AsNoTracking()
                .Where(h => !h.IsDeleted && ids.Contains(h.ProductoId) && h.FechaCambio > evento.Fecha)
                .Select(h => h.ProductoId)
                .Distinct()
                .ToListAsync())
            .ToHashSet();
        var conflictos = historicos
            .Where(h => productos[h.ProductoId].PrecioCompra != h.PrecioCompraNuevo || productos[h.ProductoId].PrecioVenta != h.PrecioVentaNuevo
                        || conHistorialPosterior.Contains(h.ProductoId))
            .ToList();
        if (conflictos.Count > 0)
        {
            var resumen = string.Join("; ", conflictos.Take(5).Select(h => productos[h.ProductoId].Codigo));
            var resto = conflictos.Count > 5 ? $" y {conflictos.Count - 5} más" : string.Empty;
            _logger.LogWarning(
                "Deshacer la planilla de precios {LoteId} rechazado por {User}: {Cantidad} producto(s) cambiaron después ({Resumen}{Resto})",
                importacionLoteId, usuario, conflictos.Count, resumen, resto);
            return Falla(
                $"No se puede deshacer: {conflictos.Count} producto(s) cambiaron de costo o de precio después de la planilla " +
                $"({resumen}{resto}). Deshacerla pisaría esos cambios: corregilos a mano.");
        }

        var motivo = $"Reversion evento #{evento.Id}";
        var detalles = new List<CambioPrecioDetalle>();
        var nuevos = new List<PrecioHistorico>();
        foreach (var h in historicos)
        {
            var p = productos[h.ProductoId];
            if (h.PrecioVentaNuevo != h.PrecioVentaAnterior)
                detalles.Add(new CambioPrecioDetalle
                {
                    ProductoId = p.Id,
                    PrecioAnterior = p.PrecioVenta,
                    PrecioNuevo = h.PrecioVentaAnterior,
                    CreatedAt = now,
                    CreatedBy = usuario
                });
            nuevos.Add(new PrecioHistorico
            {
                ProductoId = p.Id,
                PrecioCompraAnterior = p.PrecioCompra,
                PrecioCompraNuevo = h.PrecioCompraAnterior,
                PrecioVentaAnterior = p.PrecioVenta,
                PrecioVentaNuevo = h.PrecioVentaAnterior,
                MotivoCambio = $"Deshacer planilla de precios #{importacionLoteId}",
                FechaCambio = now,
                UsuarioModificacion = usuario,
                PuedeRevertirse = false,
                CreatedAt = now,
                CreatedBy = usuario
            });
            p.PrecioCompra = h.PrecioCompraAnterior;
            p.PrecioVenta = h.PrecioVentaAnterior;
            p.UpdatedAt = now;
            p.UpdatedBy = usuario;
        }

        var reversion = new CambioPrecioEvento
        {
            Fecha = now,
            Usuario = usuario,
            Alcance = "reversion",
            ValorPorcentaje = 0m,
            Motivo = motivo,
            FiltrosJson = evento.FiltrosJson,
            CantidadProductos = historicos.Count,
            CreatedAt = now,
            CreatedBy = usuario,
            Detalles = detalles
        };

        try
        {
            _context.CambioPrecioEventos.Add(reversion);
            _context.PreciosHistoricos.AddRange(nuevos);
            await _context.SaveChangesAsync();
            await _context.ImportacionLotes
                .Where(l => l.Id == importacionLoteId)
                .ExecuteUpdateAsync(s => s.SetProperty(l => l.Resumen, $"Evento de precios #{evento.Id}; deshecha con el evento #{reversion.Id}"));
            await transaction.CommitAsync();
        }
        catch (DbUpdateConcurrencyException ex)
        {
            await transaction.RollbackAsync();
            _context.ChangeTracker.Clear();
            _logger.LogWarning(ex, "Conflicto de concurrencia al deshacer la planilla de precios {LoteId}.", importacionLoteId);
            return (false, "Un producto de la planilla cambió mientras se deshacía. No se cambió nada: revisá los precios e intentá de nuevo.");
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            _context.ChangeTracker.Clear();
            _logger.LogError(ex, "Error al deshacer la planilla de precios {LoteId}.", importacionLoteId);
            throw;
        }

        _logger.LogInformation(
            "Planilla de precios {LoteId} deshecha por {User}: {Cantidad} producto(s), evento {EventoId}",
            importacionLoteId, usuario, historicos.Count, reversion.Id);
        return (true, $"Se deshizo la planilla: volvieron el costo y el precio de {historicos.Count} producto(s).");

        (bool, string) Falla(string mensaje)
        {
            _context.ChangeTracker.Clear();
            return (false, mensaje);
        }
    }

    public async Task<PriceChangeBatch> CrearLoteDesdePlanillaAsync(
        int importacionLoteId, int listaId, string nombre, IReadOnlyList<CambioListaPlanilla> cambios)
    {
        if (cambios == null || cambios.Count == 0)
            throw new InvalidOperationException("La planilla no trae cambios para la lista.");
        if (cambios.Select(c => c.ProductoId).Distinct().Count() != cambios.Count)
            throw new InvalidOperationException("La planilla trae un producto más de una vez.");
        foreach (var c in cambios)
        {
            var problema = c.Movimiento switch
            {
                MovimientoListaPlanilla.Cambiar when c.PrecioAnterior == null || c.CostoAnterior == null => "no tiene precio en la lista.",
                MovimientoListaPlanilla.Agregar when c.PrecioAnterior != null => "ya tiene precio en la lista.",
                MovimientoListaPlanilla.Quitar when c.PrecioAnterior == null || c.CostoAnterior == null => "no tiene precio en la lista.",
                MovimientoListaPlanilla.Quitar => null,
                MovimientoListaPlanilla.Cambiar or MovimientoListaPlanilla.Agregar => c.PrecioNuevo is { } precio
                    ? ProblemaDeImportePlanilla(precio, esPrecio: true)
                    : "falta el precio nuevo.",
                _ => "la fila no se entiende.",
            };
            if (problema != null)
                throw new InvalidOperationException($"{c.Codigo}: {problema}");
        }

        var usuario = GetCurrentUser();
        var now = DateTime.UtcNow;

        await using var transaction = await _context.Database.BeginTransactionAsync();
        var referencia = await ReferenciaMonetaria.BloquearYLeerAsync(_context);
        if (referencia.Dolarizado)
            throw new InvalidOperationException(MensajePlanillaDolarizada);

        var lista = await _context.ListasPrecios.AsNoTracking()
            .FirstOrDefaultAsync(l => l.Id == listaId && !l.IsDeleted && l.Activa)
            ?? throw new InvalidOperationException("La lista de precios no existe o no está activa.");

        // Una sola vez, como la planilla de precios: la vista previa pasa a Aplicado en esta transacción.
        var tomada = await _context.ImportacionLotes
            .Where(l => l.Id == importacionLoteId && l.Tipo == TipoImportacionLote.PreciosLista && l.Estado == EstadoImportacionLote.Simulado)
            .ExecuteUpdateAsync(s => s
                .SetProperty(l => l.Estado, EstadoImportacionLote.Aplicado)
                .SetProperty(l => l.Fin, now));
        if (tomada == 0)
            throw new InvalidOperationException(MensajePlanillaYaUsada);

        var ids = cambios.Select(c => c.ProductoId).ToList();
        var productos = await _context.Productos.AsNoTracking()
            .Where(p => ids.Contains(p.Id) && !p.IsDeleted)
            .ToDictionaryAsync(p => p.Id);
        var faltantes = cambios.Where(c => !productos.ContainsKey(c.ProductoId)).ToList();
        if (faltantes.Count > 0)
            throw new InvalidOperationException(
                $"{faltantes.Count} producto(s) de la planilla ya no existen (por ejemplo {faltantes[0].Codigo}). No se armó el lote: descargá la planilla de nuevo.");

        var vigentes = (await _context.ProductosPrecios.AsNoTracking()
                .Where(p => p.ListaId == listaId && p.EsVigente && !p.IsDeleted && ids.Contains(p.ProductoId))
                .ToListAsync())
            .GroupBy(p => p.ProductoId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(p => p.VigenciaDesde).First());

        // Todo o nada: la lista tiene que seguir como en la vista previa (el mismo control que hace el lote al aplicarse).
        var distintos = cambios.Where(c => vigentes.TryGetValue(c.ProductoId, out var v)
                ? c.Movimiento == MovimientoListaPlanilla.Agregar || v.Precio != c.PrecioAnterior || v.Costo != c.CostoAnterior
                : c.Movimiento != MovimientoListaPlanilla.Agregar)
            .ToList();
        if (distintos.Count > 0)
            throw new InvalidOperationException(
                $"{distintos.Count} precio(s) de la lista cambiaron desde la vista previa (por ejemplo {distintos[0].Codigo}). " +
                "No se armó el lote: descargá la planilla de nuevo.");

        // D1: quitar un producto de la lista deja que la venta cobre su precio base: sin precio base, se quedaría sin precio.
        var sinBase = cambios.Where(c => c.Movimiento == MovimientoListaPlanilla.Quitar && productos[c.ProductoId].PrecioVenta <= 0).ToList();
        if (sinBase.Count > 0)
            throw new InvalidOperationException(
                $"{sinBase[0].Codigo} no tiene precio de venta base: si se quita de la lista no tendría precio. No se armó el lote.");

        var items = new List<PriceChangeItem>();
        foreach (var c in cambios)
        {
            var p = productos[c.ProductoId];
            var (anterior, nuevo, costo, margenAnterior) = c.Movimiento switch
            {
                MovimientoListaPlanilla.Agregar => (p.PrecioVenta, c.PrecioNuevo!.Value, p.PrecioCompra, MargenPlanilla(p.PrecioVenta, p.PrecioCompra)),
                MovimientoListaPlanilla.Quitar => (c.PrecioAnterior!.Value, p.PrecioVenta, c.CostoAnterior!.Value,
                    MargenPlanilla(c.PrecioAnterior!.Value, c.CostoAnterior!.Value)),
                _ => (c.PrecioAnterior!.Value, c.PrecioNuevo!.Value, c.CostoAnterior!.Value,
                    MargenPlanilla(c.PrecioAnterior!.Value, c.CostoAnterior!.Value)),
            };
            var margenNuevo = MargenPlanilla(nuevo, costo);
            var item = new PriceChangeItem
            {
                ProductoId = p.Id,
                ListaId = listaId,
                ProductoCodigo = p.Codigo.Length <= 50 ? p.Codigo : p.Codigo[..50],
                ProductoNombre = p.Nombre.Length <= 200 ? p.Nombre : p.Nombre[..200],
                PrecioAnterior = anterior,
                PrecioNuevo = nuevo,
                DiferenciaValor = nuevo - anterior,
                DiferenciaPorcentaje = PorcentajePlanilla(anterior, nuevo),
                Costo = costo,
                MargenAnterior = margenAnterior,
                MargenNuevo = margenNuevo,
            };
            (item.TieneAdvertencia, item.MensajeAdvertencia) = c.Movimiento switch
            {
                MovimientoListaPlanilla.Agregar => (true, "Se agrega a la lista (hasta ahora se vende al precio base)."),
                MovimientoListaPlanilla.Quitar => (true, "Se quita de la lista: se va a vender al precio base."),
                _ when margenNuevo < 0 => (true, $"Margen negativo: {margenNuevo:F2}%"),
                _ => (false, (string?)null),
            };
            items.Add(item);
        }

        var agregados = cambios.Where(c => c.Movimiento == MovimientoListaPlanilla.Agregar).Select(c => c.ProductoId).Order().ToList();
        var quitados = cambios.Where(c => c.Movimiento == MovimientoListaPlanilla.Quitar).Select(c => c.ProductoId).Order().ToList();
        var promedio = Math.Clamp(Math.Round(items.Average(i => Math.Abs(i.DiferenciaPorcentaje)), 2), 0m, 999.99m);
        var conSigno = Math.Round(items.Average(i => i.DiferenciaPorcentaje), 2);
        var nombreLote = string.IsNullOrWhiteSpace(nombre) ? $"Planilla de la lista {lista.Nombre}" : nombre.Trim();

        var batch = new PriceChangeBatch
        {
            Nombre = nombreLote.Length <= 200 ? nombreLote : nombreLote[..200],
            TipoCambio = TipoCambio.AsignacionDirecta,
            // El lote no tiene un valor único: se muestra el cambio promedio de los precios.
            TipoAplicacion = conSigno < 0 ? TipoAplicacion.Disminucion : TipoAplicacion.Aumento,
            ValorCambio = Math.Abs(conSigno),
            AlcanceJson = JsonSerializer.Serialize(new { origen = "planilla", importacionLoteId, listaId, agregados, quitados }),
            ListasAfectadasJson = JsonSerializer.Serialize(new[] { listaId }),
            Estado = EstadoBatch.Simulado,
            SolicitadoPor = usuario,
            FechaSolicitud = now,
            CantidadProductos = items.Count,
            PorcentajePromedioCambio = promedio,
            Notas = $"Armado con la planilla de la lista «{lista.Nombre}» (planilla #{importacionLoteId}).",
            SimulacionJson = JsonSerializer.Serialize(new
            {
                totalProductos = items.Count,
                totalItems = items.Count,
                promedioAumento = promedio,
                itemsConAdvertencia = items.Count(i => i.TieneAdvertencia),
                agregados = agregados.Count,
                quitados = quitados.Count
            }),
            Items = items
        };

        try
        {
            _context.PriceChangeBatches.Add(batch);
            await _context.SaveChangesAsync();
            batch.RequiereAutorizacion = await RequiereAutorizacionAsync(batch.Id);
            await _context.SaveChangesAsync();
            await _context.ImportacionLotes
                .Where(l => l.Id == importacionLoteId)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(l => l.Modificados, items.Count)
                    .SetProperty(l => l.Resumen, $"Lote de precios #{batch.Id}"));
            await _context.ImportacionLoteItems
                .Where(i => i.ImportacionLoteId == importacionLoteId && i.Accion == AccionImportacionItem.Modificar)
                .ExecuteUpdateAsync(s => s.SetProperty(i => i.Aplicado, true));
            await transaction.CommitAsync();
        }
        catch
        {
            await transaction.RollbackAsync();
            _context.ChangeTracker.Clear();
            throw;
        }

        _logger.LogInformation(
            "Lote {BatchId} armado con la planilla {LoteId} de la lista {ListaId} por {User}: {Items} precio(s), {Agregados} agregado(s), {Quitados} quitado(s)",
            batch.Id, importacionLoteId, listaId, usuario, items.Count, agregados.Count, quitados.Count);
        return batch;
    }

    /// <summary>
    /// PLA-002: productos que el lote agrega a la lista (no tenían precio en ella) y que quita (cierra su precio: la venta cobra
    /// el precio base). Solo los lotes armados con la planilla de una lista, y sus reversiones, los tienen; en los demás, vacíos.
    /// </summary>
    private static (HashSet<int> Agregados, HashSet<int> Quitados) MovimientosDeLista(string? alcanceJson)
    {
        var agregados = new HashSet<int>();
        var quitados = new HashSet<int>();
        if (string.IsNullOrWhiteSpace(alcanceJson))
            return (agregados, quitados);
        try
        {
            using var documento = JsonDocument.Parse(alcanceJson);
            if (documento.RootElement.ValueKind != JsonValueKind.Object)
                return (agregados, quitados);
            foreach (var (propiedad, destino) in new[] { ("agregados", agregados), ("quitados", quitados) })
                if (documento.RootElement.TryGetProperty(propiedad, out var ids) && ids.ValueKind == JsonValueKind.Array)
                    foreach (var id in ids.EnumerateArray())
                        if (id.ValueKind == JsonValueKind.Number && id.TryGetInt32(out var productoId))
                            destino.Add(productoId);
        }
        catch (JsonException)
        {
        }
        return (agregados, quitados);
    }

    /// <summary>La reversión de un lote que agrega o quita productos hace lo contrario: quita los agregados y vuelve los quitados.</summary>
    private static string AlcanceDeLaReversion(string alcanceJson, int batchId)
    {
        var (agregados, quitados) = MovimientosDeLista(alcanceJson);
        return agregados.Count + quitados.Count == 0
            ? alcanceJson
            : JsonSerializer.Serialize(new { origen = "reversion", batchId, agregados = quitados.Order().ToList(), quitados = agregados.Order().ToList() });
    }

    #endregion

    private static bool EsMontoFijo(string? tipoCambio)
        => tipoCambio?.Trim().ToLowerInvariant() is "montofijo" or "monto" or "absoluto" or "valorabsoluto";

    private static string NormalizarRedondeo(string? redondeo)
        => redondeo?.Trim().ToLowerInvariant() switch
        {
            "entero" => "entero",
            "99" => "99",
            _ => "none"
        };

    /// <summary>
    /// Precio nuevo sobre el precio base: % o monto fijo (el valor puede ser negativo = baja),
    /// siempre a 2 decimales, más el redondeo opcional ("entero" o ".99").
    /// Usado tanto por la vista previa como por la aplicación para que ambas coincidan.
    /// </summary>
    public static decimal CalcularPrecioBase(decimal precioAnterior, string? tipoCambio, decimal valor, string? redondeo)
    {
        var bruto = EsMontoFijo(tipoCambio)
            ? precioAnterior + valor
            : precioAnterior * (1 + (valor / 100m));

        var nuevo = Math.Round(bruto, 2, MidpointRounding.AwayFromZero);

        return NormalizarRedondeo(redondeo) switch
        {
            "entero" => Math.Round(nuevo, 0, MidpointRounding.AwayFromZero),
            "99" => nuevo <= 0 ? nuevo : Math.Floor(nuevo) + 0.99m,
            _ => nuevo
        };
    }

    public async Task<List<FilaSimulacionPrecio>> SimularCambioPrecioBaseAsync(
        string? tipoCambio,
        decimal valor,
        string? redondeo,
        List<int>? categoriaIds = null,
        List<int>? marcaIds = null,
        List<int>? productoIds = null)
    {
        var query = _context.Productos
            .AsNoTracking()
            .Where(p => !p.IsDeleted);

        if (productoIds != null && productoIds.Any())
        {
            // Selección explícita: se respeta tal cual (incluye productos inactivos tildados).
            query = query.Where(p => productoIds.Contains(p.Id));
        }
        else
        {
            query = query.Where(p => p.Activo);

            if (categoriaIds != null && categoriaIds.Any())
                query = query.Where(p => categoriaIds.Contains(p.CategoriaId));

            if (marcaIds != null && marcaIds.Any())
                query = query.Where(p => marcaIds.Contains(p.MarcaId));
        }

        var productos = await query
            .Select(p => new
            {
                p.Id,
                p.Codigo,
                p.Nombre,
                p.PrecioVenta,
                Categoria = p.Categoria != null ? p.Categoria.Nombre : "",
                Marca = p.Marca != null ? p.Marca.Nombre : ""
            })
            .OrderBy(p => p.Codigo)
            .ToListAsync();

        return productos.Select(p => new FilaSimulacionPrecio
        {
            ProductoId = p.Id,
            Codigo = p.Codigo,
            Nombre = p.Nombre,
            Categoria = p.Categoria,
            Marca = p.Marca,
            ListaId = 0,
            ListaNombre = "Precio base",
            PrecioActual = p.PrecioVenta,
            PrecioNuevo = CalcularPrecioBase(p.PrecioVenta, tipoCambio, valor, redondeo)
        }).ToList();
    }

    private static List<int> ParseProductoIds(string? productoIdsText)
    {
        if (string.IsNullOrWhiteSpace(productoIdsText))
            return new List<int>();

        var tokens = productoIdsText.Split(
            new[] { ',', ';', '\n', '\r', '\t', ' ' },
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        return tokens
            .Select(token => int.TryParse(token, out var id) ? id : 0)
            .Where(id => id > 0)
            .Distinct()
            .ToList();
    }

    private sealed class FiltrosCatalogoDto
    {
        public int? CategoriaId { get; set; }
        public int? MarcaId { get; set; }
        public string? Busqueda { get; set; }
        public bool? SoloActivos { get; set; }
        public bool? StockBajo { get; set; }
        public int? ListaPrecioId { get; set; }
    }

    #endregion

    #region Consulta de Precios Vigentes

    public async Task<ProductoPrecioLista?> GetPrecioVigenteAsync(
        int productoId,
        int listaId,
        DateTime? fecha = null)
    {
        fecha ??= DateTime.UtcNow;

        return await _context.ProductosPrecios
            .AsNoTracking()
            .Include(p => p.Producto)
            .Include(p => p.Lista)
            .Where(p => p.ProductoId == productoId
                     && p.ListaId == listaId
                     && p.VigenciaDesde <= fecha
                     && (p.VigenciaHasta == null || p.VigenciaHasta >= fecha)
                     && p.EsVigente
                     && !p.IsDeleted
                     && !p.Producto.IsDeleted
                     && !p.Lista.IsDeleted)
            .OrderByDescending(p => p.VigenciaDesde)
            .FirstOrDefaultAsync();
    }

    public async Task<Dictionary<int, ProductoPrecioLista>> GetPreciosVigentesBatchAsync(
        IEnumerable<int> productoIds,
        int listaId,
        DateTime? fecha = null)
    {
        fecha ??= DateTime.UtcNow;

        var ids = productoIds.ToList();
        if (ids.Count == 0)
            return new Dictionary<int, ProductoPrecioLista>();

        // Una sola query para todos los productos: filtramos por lista y vigencia,
        // luego agrupamos en memoria tomando el precio más reciente por producto.
        var precios = await _context.ProductosPrecios
            .AsNoTracking()
            .Where(p => ids.Contains(p.ProductoId)
                     && p.ListaId == listaId
                     && p.VigenciaDesde <= fecha
                     && (p.VigenciaHasta == null || p.VigenciaHasta >= fecha)
                     && p.EsVigente
                     && !p.IsDeleted)
            .OrderByDescending(p => p.VigenciaDesde)
            .ToListAsync();

        return precios
            .GroupBy(p => p.ProductoId)
            .ToDictionary(g => g.Key, g => g.First());
    }

    public async Task<List<ProductoPrecioLista>> GetPreciosProductoAsync(
        int productoId,
        DateTime? fecha = null)
    {
        fecha ??= DateTime.UtcNow;

        return await _context.ProductosPrecios
            .AsNoTracking()
            .Include(p => p.Lista)
            .Where(p => p.ProductoId == productoId
                     && p.VigenciaDesde <= fecha
                     && (p.VigenciaHasta == null || p.VigenciaHasta >= fecha)
                     && p.EsVigente
                     && !p.IsDeleted
                     && p.Producto != null
                     && !p.Producto.IsDeleted
                     && !p.Lista.IsDeleted)
            .OrderBy(p => p.Lista.Orden)
            .ToListAsync();
    }

    public async Task<List<ProductoPrecioLista>> GetHistorialPreciosAsync(
        int productoId,
        int listaId)
    {
        return await _context.ProductosPrecios
            .AsNoTracking()
            .Include(p => p.Lista)
            .Include(p => p.Batch)
            .Where(p => p.ProductoId == productoId &&
                        p.ListaId == listaId &&
                        !p.IsDeleted &&
                        p.Producto != null &&
                        !p.Producto.IsDeleted)
            .OrderByDescending(p => p.VigenciaDesde)
            .ToListAsync();
    }

    #endregion

    #region Gestión de Precios Individuales

    public async Task<ProductoPrecioLista> SetPrecioManualAsync(
        int productoId,
        int listaId,
        decimal precio,
        decimal costo,
        DateTime? vigenciaDesde = null,
        string? notas = null)
    {
        if (precio <= 0)
            throw new InvalidOperationException("El precio debe ser mayor a cero.");

        if (precio > Validation.MontoArgentinoAttribute.Maximo)
            throw new InvalidOperationException($"El precio no puede superar {Validation.MontoArgentinoAttribute.Maximo:N0}.");

        if (costo < 0)
            throw new InvalidOperationException("El costo no puede ser negativo.");

        if (decimal.Round(precio, 2) != precio || decimal.Round(costo, 2) != costo)
            throw new InvalidOperationException("El precio y el costo admiten hasta dos decimales.");

        notas = string.IsNullOrWhiteSpace(notas) ? null : notas.Trim();
        LongitudTexto.Validar(notas, 500, "Las notas");

        var ahora = DateTime.UtcNow;
        vigenciaDesde ??= ahora;

        // Un precio con vigencia futura dejaría al producto sin precio en la lista hasta esa fecha
        // (el anterior se cierra de inmediato), y el resolvedor cae al precio base.
        if (vigenciaDesde.Value > ahora.AddMinutes(1))
            throw new InvalidOperationException("La vigencia no puede ser futura: el precio anterior quedaría sin vigencia hasta esa fecha.");

        using var transaction = await _context.Database.BeginTransactionAsync();
        await MonedaBloqueo.TomarAsync(_context, MonedaBloqueo.Precios, exclusivo: false);

        var now = DateTime.UtcNow;
        var currentUser = GetCurrentUser();

        var productoExiste = await _context.Productos.AnyAsync(p => p.Id == productoId && !p.IsDeleted);
        if (!productoExiste)
            throw new InvalidOperationException($"Producto {productoId} no encontrado");

        var lista = await _context.ListasPrecios.AsNoTracking()
            .FirstOrDefaultAsync(l => l.Id == listaId && !l.IsDeleted);
        if (lista == null)
            throw new InvalidOperationException($"Lista {listaId} no encontrada");

        // Margen mínimo: solo si la lista lo define (la lista sin mínimo no restringe el alta manual).
        var margenCalculado = costo > 0 ? ((precio - costo) / costo) * 100 : 0;
        if (lista.MargenMinimoPorcentaje.HasValue && costo > 0 && margenCalculado < lista.MargenMinimoPorcentaje.Value)
            throw new InvalidOperationException(
                $"El margen {margenCalculado:F2}% es inferior al mínimo permitido de la lista ({lista.MargenMinimoPorcentaje.Value:F2}%).");

        var vigenteActual = await _context.ProductosPrecios.AsNoTracking()
            .Where(p => p.ProductoId == productoId && p.ListaId == listaId && p.EsVigente && !p.IsDeleted)
            .OrderByDescending(p => p.VigenciaDesde)
            .FirstOrDefaultAsync();
        if (vigenteActual != null && vigenciaDesde.Value <= vigenteActual.VigenciaDesde)
            throw new InvalidOperationException("La vigencia debe ser posterior a la del precio vigente actual.");

        // Persist updates first to avoid violating the unique vigente constraint.
        // Se cierra EXACTAMENTE el precio que se validó (por Id) y solo si sigue vigente: si otro usuario lo cerró entre la lectura
        // y esta sentencia (precio manual o lote simultáneo), no se pisa su precio nuevo ni se invierte la vigencia: conflicto.
        if (vigenteActual != null)
        {
            // Dos cambios con menos de un segundo de diferencia no pueden dejar el cierre antes del inicio del precio que se cierra.
            var hastaDelAnterior = Max(vigenciaDesde.Value.AddSeconds(-1), vigenteActual.VigenciaDesde);
            var cerrados = await _context.ProductosPrecios
                .Where(p => p.Id == vigenteActual.Id && p.EsVigente && !p.IsDeleted)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(p => p.EsVigente, false)
                    .SetProperty(p => p.VigenciaHasta, hastaDelAnterior)
                    .SetProperty(p => p.UpdatedAt, now)
                    .SetProperty(p => p.UpdatedBy, currentUser));
            if (cerrados != 1)
            {
                await transaction.RollbackAsync();
                throw new InvalidOperationException(
                    "Otro usuario cambió el precio de este producto en esta lista al mismo tiempo. Recargá e intentá de nuevo.");
            }
        }

        // Crear nuevo precio
        var margenValor = precio - costo;
        var margenPorcentaje = costo > 0 ? (margenValor / costo) * 100 : 0;

        var nuevoPrecio = new ProductoPrecioLista
        {
            ProductoId = productoId,
            ListaId = listaId,
            VigenciaDesde = vigenciaDesde.Value,
            Costo = costo,
            Precio = precio,
            MargenValor = margenValor,
            MargenPorcentaje = margenPorcentaje,
            EsManual = true,
            EsVigente = true,
            CreadoPor = currentUser,
            Notas = notas
        };

        _context.ProductosPrecios.Add(nuevoPrecio);
        try
        {
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (DbUpdateException ex)
        {
            await transaction.RollbackAsync();
            _context.Entry(nuevoPrecio).State = EntityState.Detached;
            _logger.LogWarning(ex, "Conflicto al fijar precio manual: Producto {ProductoId}, Lista {ListaId}", productoId, listaId);
            throw new InvalidOperationException(
                "Otro usuario cambió el precio de este producto en esta lista al mismo tiempo. Recargá e intentá de nuevo.");
        }

        _logger.LogInformation(
            "Precio manual establecido: Producto {ProductoId}, Lista {ListaId}, Precio {Precio} por {User}",
            productoId, listaId, precio, GetCurrentUser());

        return nuevoPrecio;
    }

    private static DateTime Max(DateTime a, DateTime b) => a >= b ? a : b;

    public async Task<decimal> CalcularPrecioAutomaticoAsync(
        int productoId,
        int listaId,
        decimal costo)
    {
        var lista = await _context.ListasPrecios
            .FirstOrDefaultAsync(l => l.Id == listaId && !l.IsDeleted);
        if (lista == null)
            throw new InvalidOperationException($"Lista {listaId} no encontrada");

        return CalcularPrecioSugerido(lista, costo);
    }

    #endregion

    #region Cambios Masivos - Simulación

    public async Task<PriceChangeBatch> SimularCambioMasivoAsync(
        string nombre,
        TipoCambio tipoCambio,
        TipoAplicacion tipoAplicacion,
        decimal valorCambio,
        List<int> listasIds,
        List<int>? categoriaIds = null,
        List<int>? marcaIds = null,
        List<int>? productoIds = null)
    {
        var currentUser = GetCurrentUser();

        // La simulación lee precios y guarda importes calculados sobre ellos: todo bajo el mismo período y cotización.
        await using var transaccion = await _context.Database.BeginTransactionAsync();
        var referencia = await ReferenciaMonetaria.BloquearYLeerAsync(_context);

        // Obtener productos afectados
        var query = _context.Productos
            .Where(p => !p.IsDeleted)
            .AsQueryable();

        if (productoIds != null && productoIds.Any())
        {
            query = query.Where(p => productoIds.Contains(p.Id));
        }
        else
        {
            if (categoriaIds != null && categoriaIds.Any())
                query = query.Where(p => categoriaIds.Contains(p.CategoriaId));

            if (marcaIds != null && marcaIds.Any())
                query = query.Where(p => marcaIds.Contains(p.MarcaId));
        }

        var productos = await query.ToListAsync();

        // Crear batch
        var batch = new PriceChangeBatch
        {
            Nombre = nombre,
            TipoCambio = tipoCambio,
            TipoAplicacion = tipoAplicacion,
            ValorCambio = valorCambio,
            AlcanceJson = JsonSerializer.Serialize(new
            {
                categorias = categoriaIds,
                marcas = marcaIds,
                productos = productoIds
            }),
            ListasAfectadasJson = JsonSerializer.Serialize(listasIds),
            Estado = EstadoBatch.Simulado,
            SolicitadoPor = currentUser,
            FechaSolicitud = DateTime.UtcNow
        };

        _context.PriceChangeBatches.Add(batch);
        await _context.SaveChangesAsync();

        // Cargar TODOS los precios vigentes de una vez (optimización N+1)
        var productoIds2 = productos.Select(p => p.Id).ToList();
        var fechaActual = DateTime.UtcNow;
        var preciosVigentes = await _context.ProductosPrecios
            .Include(p => p.Producto)
            .Include(p => p.Lista)
            .Where(p => productoIds2.Contains(p.ProductoId)
                     && listasIds.Contains(p.ListaId)
                     && p.VigenciaDesde <= fechaActual
                     && (p.VigenciaHasta == null || p.VigenciaHasta >= fechaActual)
                     && p.EsVigente
                     && !p.IsDeleted
                     && !p.Producto.IsDeleted
                     && !p.Lista.IsDeleted)
            .ToListAsync();

        // Crear diccionario para lookup rápido O(1)
        var preciosPorProductoYLista = preciosVigentes
            .GroupBy(p => (p.ProductoId, p.ListaId))
            .ToDictionary(
                g => g.Key,
                g => g.OrderByDescending(p => p.VigenciaDesde).First()
            );

        // Crear items de simulación
        var items = new List<PriceChangeItem>();
        decimal sumatoriaCambios = 0;
        int countCambios = 0;

        foreach (var producto in productos)
        {
            foreach (var listaId in listasIds)
            {
                // Lookup en memoria O(1) en lugar de query
                var key = (ProductoId: producto.Id, ListaId: listaId);
                if (!preciosPorProductoYLista.TryGetValue(key, out var precioActual))
                {
                    _logger.LogWarning(
                        "Producto {ProductoId} no tiene precio en lista {ListaId}",
                        producto.Id, listaId);
                    continue;
                }

                // Calcular nuevo precio
                decimal precioNuevo = CalcularNuevoPrecio(
                    precioActual.Precio,
                    precioActual.Costo,
                    tipoCambio,
                    tipoAplicacion,
                    valorCambio);

                if (referencia.Dolarizado)
                    precioNuevo = Math.Round(precioNuevo, 2, MidpointRounding.AwayFromZero);

                var diferencia = precioNuevo - precioActual.Precio;
                var diferenciaPorcentaje = precioActual.Precio > 0
                    ? (diferencia / precioActual.Precio) * 100
                    : 0;

                // Sin costo (0 = «Sin costo», D-15) el margen no se conoce: la vista previa muestra «—» en vez de 0 %.
                decimal? margenNuevo = precioActual.Costo > 0
                    ? ((precioNuevo - precioActual.Costo) / precioActual.Costo) * 100
                    : null;

                var item = new PriceChangeItem
                {
                    BatchId = batch.Id,
                    ProductoId = producto.Id,
                    ListaId = listaId,
                    ProductoCodigo = producto.Codigo,
                    ProductoNombre = producto.Nombre,
                    PrecioAnterior = precioActual.Precio,
                    PrecioNuevo = precioNuevo,
                    DiferenciaValor = diferencia,
                    DiferenciaPorcentaje = diferenciaPorcentaje,
                    Costo = precioActual.Costo,
                    PrecioAnteriorUsd = precioActual.PrecioUsd,
                    PrecioNuevoUsd = referencia.Usd(precioNuevo),
                    CostoUsd = precioActual.CostoUsd,
                    MargenAnterior = precioActual.Costo > 0 ? precioActual.MargenPorcentaje : null,
                    MargenNuevo = margenNuevo
                };

                // Validar advertencias. Un precio cero o negativo se informa primero: es el caso que AplicarBatchAsync
                // rechaza (antes quedaba tapado por la advertencia de margen negativo, que siempre lo acompaña).
                if (precioNuevo <= 0)
                {
                    item.TieneAdvertencia = true;
                    // Un porcentaje sobre el costo da cero cuando el producto no tiene costo registrado: la causa es el costo, no el %.
                    item.MensajeAdvertencia = tipoCambio == TipoCambio.PorcentajeSobreCosto && precioActual.Costo <= 0
                        ? "Precio resultante es cero o negativo porque no tiene costo registrado: no se podrá aplicar"
                        : "Precio resultante es cero o negativo: no se podrá aplicar";
                }
                else if (precioNuevo > Validation.MontoArgentinoAttribute.Maximo)
                {
                    item.TieneAdvertencia = true;
                    item.MensajeAdvertencia = $"Precio resultante mayor a {Validation.MontoArgentinoAttribute.Maximo:N0}: no se podrá aplicar";
                }
                else if (margenNuevo < 0)
                {
                    item.TieneAdvertencia = true;
                    item.MensajeAdvertencia = $"Margen negativo: {margenNuevo:F2}%";
                }

                items.Add(item);

                sumatoriaCambios += Math.Abs(diferenciaPorcentaje);
                countCambios++;
            }
        }

        _context.PriceChangeItems.AddRange(items);

        // Actualizar batch con estadísticas
        batch.PorcentajePromedioCambio = countCambios > 0
            ? sumatoriaCambios / countCambios
            : 0;

        batch.SimulacionJson = JsonSerializer.Serialize(new
        {
            totalProductos = productos.Count,
            totalItems = items.Count,
            promedioAumento = batch.PorcentajePromedioCambio,
            itemsConAdvertencia = items.Count(i => i.TieneAdvertencia)
        });

        // Verificar si requiere autorización
        batch.RequiereAutorizacion = await RequiereAutorizacionAsync(batch.Id);

        // Cantidad de productos realmente afectados (distinct por ProductoId)
        batch.CantidadProductos = items.Select(i => i.ProductoId).Distinct().Count();

        await _context.SaveChangesAsync();
        await transaccion.CommitAsync();

        _logger.LogInformation(
            "Simulación creada: {BatchId} - {Nombre} por {User}",
            batch.Id, batch.Nombre, currentUser);

        return batch;
    }

    private decimal CalcularNuevoPrecio(
        decimal precioActual,
        decimal costo,
        TipoCambio tipoCambio,
        TipoAplicacion tipoAplicacion,
        decimal valorCambio)
    {
        decimal precioNuevo = precioActual;
        decimal baseCalculo = precioActual;

        // Determinar la base de cálculo según el tipo de cambio
        switch (tipoCambio)
        {
            case TipoCambio.PorcentajeSobrePrecioActual:
                baseCalculo = precioActual;
                break;

            case TipoCambio.PorcentajeSobreCosto:
                baseCalculo = costo;
                break;

            case TipoCambio.ValorAbsoluto:
                baseCalculo = precioActual;
                break;

            case TipoCambio.AsignacionDirecta:
                return valorCambio; // Asignación directa, ignorar tipoAplicacion
        }

        // Aplicar el cambio según si es aumento o disminución
        if (tipoCambio == TipoCambio.PorcentajeSobrePrecioActual ||
            tipoCambio == TipoCambio.PorcentajeSobreCosto)
        {
            // Cambio porcentual
            if (tipoAplicacion == TipoAplicacion.Aumento)
                precioNuevo = baseCalculo * (1 + valorCambio / 100);
            else // Disminucion
                precioNuevo = baseCalculo * (1 - valorCambio / 100);
        }
        else if (tipoCambio == TipoCambio.ValorAbsoluto)
        {
            // Cambio por valor absoluto
            if (tipoAplicacion == TipoAplicacion.Aumento)
                precioNuevo = precioActual + valorCambio;
            else // Disminucion
                precioNuevo = precioActual - valorCambio;
        }

        return precioNuevo;
    }

    public async Task<PriceChangeBatch?> GetSimulacionAsync(int batchId)
    {
        return await _context.PriceChangeBatches
            .AsNoTracking()
            .Include(b => b.Items.Where(i => !i.IsDeleted))
            .FirstOrDefaultAsync(b => b.Id == batchId && !b.IsDeleted);
    }

    public async Task<List<PriceChangeItem>> GetItemsSimulacionAsync(
        int batchId,
        int skip = 0,
        int take = 50)
    {
        return await _context.PriceChangeItems
            .AsNoTracking()
            .Include(i => i.Producto)
            .Include(i => i.Lista)
            .Where(i => i.BatchId == batchId
                     && !i.IsDeleted
                     && !i.Producto.IsDeleted
                     && !i.Lista.IsDeleted)
            .OrderBy(i => i.ProductoCodigo)
            .Skip(skip)
            .Take(take)
            .ToListAsync();
    }

    public async Task<List<int>> GetBatchIdsByProductoAsync(int productoId)
    {
        return await _context.PriceChangeItems
            .AsNoTracking()
            .Where(i => i.ProductoId == productoId)
            .Select(i => i.BatchId)
            .Distinct()
            .ToListAsync();
    }

    #endregion

    #region Cambios Masivos - Autorización

    public async Task<PriceChangeBatch> AprobarBatchAsync(
        int batchId,
        string aprobadoPor,
        byte[] rowVersion,
        string? notas = null)
    {
        LongitudTexto.Validar(notas, 1000, "Las notas");
        var batch = await _context.PriceChangeBatches
            .FirstOrDefaultAsync(b => b.Id == batchId && !b.IsDeleted);
        if (batch == null)
            throw new InvalidOperationException($"Batch {batchId} no encontrado");

        if (rowVersion == null || rowVersion.Length == 0)
            throw new InvalidOperationException("RowVersion es requerido para aprobar el batch");

        _context.Entry(batch).Property(e => e.RowVersion).OriginalValue = rowVersion;

        if (batch.Estado != EstadoBatch.Simulado)
            throw new InvalidOperationException(
                $"Batch {batchId} no está en estado Simulado (estado actual: {batch.Estado})");

        batch.Estado = EstadoBatch.Aprobado;
        batch.AprobadoPor = aprobadoPor;
        batch.FechaAprobacion = DateTime.UtcNow;

        if (!string.IsNullOrEmpty(notas))
            batch.Notas = notas;

        await _context.SaveChangesAsync();

        _logger.LogInformation(
            "Batch aprobado: {BatchId} por {User}",
            batchId, aprobadoPor);

        return batch;
    }

    public async Task<PriceChangeBatch> RechazarBatchAsync(
        int batchId,
        string rechazadoPor,
        byte[] rowVersion,
        string motivo)
    {
        LongitudTexto.Validar(motivo, 500, "El motivo del rechazo");
        var batch = await _context.PriceChangeBatches
            .FirstOrDefaultAsync(b => b.Id == batchId && !b.IsDeleted);
        if (batch == null)
            throw new InvalidOperationException($"Batch {batchId} no encontrado");

        if (rowVersion == null || rowVersion.Length == 0)
            throw new InvalidOperationException("RowVersion es requerido para rechazar el batch");

        _context.Entry(batch).Property(e => e.RowVersion).OriginalValue = rowVersion;

        if (batch.Estado != EstadoBatch.Simulado)
            throw new InvalidOperationException(
                $"Batch {batchId} no está en estado Simulado");

        batch.Estado = EstadoBatch.Rechazado;
        batch.MotivoRechazo = motivo;
        batch.AprobadoPor = rechazadoPor; // Quien rechaza
        batch.FechaAprobacion = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        _logger.LogInformation(
            "Batch rechazado: {BatchId} por {User} - Motivo: {Motivo}",
            batchId, rechazadoPor, motivo);

        return batch;
    }

    public async Task<PriceChangeBatch> CancelarBatchAsync(
        int batchId,
        string canceladoPor,
        byte[] rowVersion,
        string? motivo = null)
    {
        LongitudTexto.Validar(motivo, 500, "El motivo de la cancelación");
        var batch = await _context.PriceChangeBatches
            .FirstOrDefaultAsync(b => b.Id == batchId && !b.IsDeleted);
        if (batch == null)
            throw new InvalidOperationException($"Batch {batchId} no encontrado");

        if (rowVersion == null || rowVersion.Length == 0)
            throw new InvalidOperationException("RowVersion es requerido para cancelar el batch");

        _context.Entry(batch).Property(e => e.RowVersion).OriginalValue = rowVersion;

        if (batch.Estado == EstadoBatch.Aplicado)
            throw new InvalidOperationException(
                "No se puede cancelar un batch ya aplicado. Use Revertir en su lugar.");

        // N-05: cada paso deja quién lo hizo. La cancelación usa sus propios campos (antes el motivo iba a MotivoRechazo, que la
        // vista del lote no muestra para un lote cancelado, y no quedaba quién ni cuándo).
        batch.Estado = EstadoBatch.Cancelado;
        batch.CanceladoPor = canceladoPor;
        batch.FechaCancelacion = DateTime.UtcNow;
        batch.MotivoCancelacion = motivo;

        await _context.SaveChangesAsync();

        _logger.LogInformation(
            "Batch cancelado: {BatchId} por {User}",
            batchId, canceladoPor);

        return batch;
    }

    public async Task<bool> RequiereAutorizacionAsync(int batchId)
    {
        var batch = await _context.PriceChangeBatches
            .FirstOrDefaultAsync(b => b.Id == batchId && !b.IsDeleted);
        if (batch == null)
            return false;

        // Obtener umbral de configuración, por defecto 10%
        var umbralPorcentaje = _configuration.GetValue<decimal>("Precios:UmbralAutorizacionPorcentaje", 10.0m);

        return batch.PorcentajePromedioCambio.HasValue &&
               Math.Abs(batch.PorcentajePromedioCambio.Value) >= umbralPorcentaje;
    }

    #endregion

    #region Cambios Masivos - Aplicación

    public async Task<PriceChangeBatch> AplicarBatchAsync(
        int batchId,
        string aplicadoPor,
        byte[] rowVersion,
        DateTime? fechaVigencia = null)
    {
        var batch = await _context.PriceChangeBatches
            .Include(b => b.Items.Where(i => !i.IsDeleted))
            .FirstOrDefaultAsync(b => b.Id == batchId && !b.IsDeleted);

        if (batch == null)
            throw new InvalidOperationException($"Batch {batchId} no encontrado");

        if (batch.Estado != EstadoBatch.Aprobado)
            throw new InvalidOperationException(
                $"Batch {batchId} debe estar Aprobado para aplicarse (estado actual: {batch.Estado})");

        if (rowVersion == null || rowVersion.Length == 0)
            throw new InvalidOperationException("RowVersion es requerido para aplicar el batch");

        _context.Entry(batch).Property(e => e.RowVersion).OriginalValue = rowVersion;

        // PLA-002: un lote armado con la planilla de una lista también agrega productos a la lista y los quita. Al quitado no se
        // le escribe un precio (su «precio nuevo» es el base, informativo): no entra en los controles de importe.
        var (agregados, quitados) = MovimientosDeLista(batch.AlcanceJson);

        // Un precio vigente de cero o negativo rompería ventas, márgenes y listas: un descuento mayor al 100 % o un valor
        // absoluto que supera el precio solo producía una advertencia en la simulación y se aplicaba igual.
        var preciosInvalidos = batch.Items.Where(i => !quitados.Contains(i.ProductoId) && i.PrecioNuevo <= 0).ToList();
        if (preciosInvalidos.Count > 0)
        {
            var ejemplo = preciosInvalidos[0];
            var sinCosto = batch.TipoCambio == TipoCambio.PorcentajeSobreCosto ? preciosInvalidos.Count(i => i.Costo <= 0) : 0;
            throw new InvalidOperationException(
                $"El lote tiene {preciosInvalidos.Count} precio(s) resultantes en cero o negativos " +
                $"(por ejemplo {ejemplo.ProductoCodigo}: {ejemplo.PrecioNuevo:N2}). " +
                (sinCosto > 0
                    ? $"{sinCosto} no tiene(n) costo registrado, así que un porcentaje sobre el costo no se puede calcular: cargá el costo y volvé a simular, o sacalos del lote."
                    : "Corregí el porcentaje o el valor antes de aplicar."));
        }

        var preciosExcesivos = batch.Items.Where(i => !quitados.Contains(i.ProductoId) && i.PrecioNuevo > Validation.MontoArgentinoAttribute.Maximo).ToList();
        if (preciosExcesivos.Count > 0)
        {
            var ejemplo = preciosExcesivos[0];
            throw new InvalidOperationException(
                $"El lote tiene {preciosExcesivos.Count} precio(s) mayores a {Validation.MontoArgentinoAttribute.Maximo:N0} " +
                $"(por ejemplo {ejemplo.ProductoCodigo}: {ejemplo.PrecioNuevo:N2}). Corregí el porcentaje o el valor antes de aplicar.");
        }

        fechaVigencia ??= DateTime.UtcNow;

        // PLA-002: quitar un producto cierra su precio en la lista al aplicar el lote, no en la fecha elegida. Con vigencia
        // futura, la venta cobraría el precio base desde hoy.
        if (quitados.Count > 0 && fechaVigencia.Value > DateTime.UtcNow.AddMinutes(1))
            throw new InvalidOperationException(MensajeQuitadosConVigenciaFutura);

        // Aplicar en transacción
        using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            var referencia = await ReferenciaMonetaria.BloquearYLeerAsync(_context);
            if (!referencia.EsDeEstePeriodo(batch.EpocaMonetaria))
                throw new InvalidOperationException(MensajeOtroPeriodo);
            if (referencia.Dolarizado && fechaVigencia.Value > DateTime.UtcNow.AddMinutes(1))
                throw new InvalidOperationException(
                    "En modo dolarizado un lote no admite vigencia futura: el precio actual quedaría sin vigencia.");

            var nuevosPrecios = new List<ProductoPrecioLista>();
            var now = DateTime.UtcNow;

            // N-03: el lote se calculó sobre los precios de la simulación. Si alguno cambió desde entonces (precio manual, cambio
            // directo u otro lote), aplicarlo pisaría ese cambio con un importe calculado sobre un precio viejo. Todo o nada: se
            // compara ítem por ítem antes de escribir y, ante cualquier diferencia, no se aplica ninguno.
            // Un producto que se agrega a la lista tiene que seguir sin precio en ella: si alguien le cargó uno, se pisaría.
            var vigentesAnteriores = await LeerVigentesDelLoteAsync(batchId);
            // PLA-002: el agregado toma el costo del producto y el quitado pasa a cobrar el precio base, los dos del momento en
            // que se armó el lote. Si cambiaron después (otra planilla, el catálogo), lo aprobado ya no es lo que se aplicaría.
            var movidos = agregados.Concat(quitados).ToList();
            var productosMovidos = movidos.Count == 0
                ? new Dictionary<int, (decimal PrecioCompra, decimal PrecioVenta)>()
                : (await _context.Productos.AsNoTracking()
                    .Where(p => movidos.Contains(p.Id) && !p.IsDeleted)
                    .Select(p => new { p.Id, p.PrecioCompra, p.PrecioVenta })
                    .ToListAsync())
                    .ToDictionary(p => p.Id, p => (p.PrecioCompra, p.PrecioVenta));
            var desactualizados = batch.Items
                .Where(i => agregados.Contains(i.ProductoId)
                    ? vigentesAnteriores.ContainsKey((i.ProductoId, i.ListaId))
                      || !productosMovidos.TryGetValue(i.ProductoId, out var agregado) || agregado.PrecioCompra != (i.Costo ?? 0)
                    : !vigentesAnteriores.TryGetValue((i.ProductoId, i.ListaId), out var v)
                      || !SigueComoEnLaSimulacion(v, i, referencia.Dolarizado)
                      || (quitados.Contains(i.ProductoId)
                          && (!productosMovidos.TryGetValue(i.ProductoId, out var quitado)
                              || quitado.PrecioVenta <= 0 || quitado.PrecioVenta != i.PrecioNuevo)))
                .ToList();
            if (desactualizados.Count > 0)
            {
                _logger.LogWarning(
                    "Aplicación del batch {BatchId} rechazada por {User}: {Cantidad} precio(s) cambiaron desde la simulación",
                    batchId, aplicadoPor, desactualizados.Count);
                throw new InvalidOperationException(
                    $"{MensajeLoteDesactualizado} {desactualizados.Count} precio(s) del lote ya no son los de la simulación " +
                    $"(por ejemplo {desactualizados[0].ProductoCodigo}). No se aplicó ningún precio.");
            }

            foreach (var item in batch.Items)
            {
                var desde = fechaVigencia.Value;
                if (!agregados.Contains(item.ProductoId))
                {
                    // Precio vigente que este lote reemplaza. Se lo cierra por Id y solo si sigue vigente: si otro usuario lo cambió
                    // entre la lectura y la sentencia (precio manual simultáneo) no se pisa su precio; se rechaza el lote completo.
                    var vigenteAnterior = vigentesAnteriores[(item.ProductoId, item.ListaId)];

                    // La vigencia nueva nunca puede ser anterior o igual a la del precio que reemplaza (invertiría el historial).
                    if (desde <= vigenteAnterior.VigenciaDesde)
                        desde = vigenteAnterior.VigenciaDesde.AddSeconds(1);

                    var hastaDelAnterior = Max(desde.AddSeconds(-1), vigenteAnterior.VigenciaDesde);
                    var cerrados = await _context.ProductosPrecios
                        .Where(p => p.Id == vigenteAnterior.Id && p.EsVigente && !p.IsDeleted)
                        .ExecuteUpdateAsync(setters => setters
                            .SetProperty(p => p.EsVigente, false)
                            .SetProperty(p => p.VigenciaHasta, hastaDelAnterior)
                            .SetProperty(p => p.UpdatedAt, now)
                            .SetProperty(p => p.UpdatedBy, aplicadoPor));
                    if (cerrados != 1)
                        throw new InvalidOperationException(MensajeConflictoPrecioLote);
                }

                // D1: quitar el producto de la lista es solo cerrar su precio; desde ahí la venta cobra el precio base.
                if (quitados.Contains(item.ProductoId))
                {
                    item.Aplicado = true;
                    continue;
                }

                // Crear nuevo precio
                var nuevoPrecio = new ProductoPrecioLista
                {
                    ProductoId = item.ProductoId,
                    ListaId = item.ListaId,
                    VigenciaDesde = desde,
                    Costo = item.Costo ?? 0,
                    Precio = item.PrecioNuevo,
                    MargenValor = item.PrecioNuevo - (item.Costo ?? 0),
                    MargenPorcentaje = item.MargenNuevo ?? 0,
                    EsManual = false,
                    EsVigente = true,
                    BatchId = batchId,
                    CreadoPor = aplicadoPor,
                    Notas = $"Aplicado desde batch: {batch.Nombre}"
                };

                // En modo dolarizado rige la referencia en USD del lote: los pesos simulados pueden ser de una
                // cotización anterior.
                if (referencia.Dolarizado)
                    ProyectarDesdeUsd(nuevoPrecio, item.PrecioNuevoUsd, item.CostoUsd, referencia);

                nuevosPrecios.Add(nuevoPrecio);

                // Marcar item como aplicado
                item.Aplicado = true;
            }

            _context.ProductosPrecios.AddRange(nuevosPrecios);

            // Actualizar batch
            batch.Estado = EstadoBatch.Aplicado;
            batch.AplicadoPor = aplicadoPor;
            batch.FechaAplicacion = DateTime.UtcNow;
            batch.FechaVigencia = fechaVigencia;

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            _logger.LogInformation(
                "Batch aplicado exitosamente: {BatchId} - {CantidadItems} items por {User}",
                batchId, batch.Items.Count, aplicadoPor);

            return batch;
        }
        catch (DbUpdateException ex) when (EsViolacionIndicePrecioVigente(ex))
        {
            // Un precio manual (u otro lote) quedó vigente entre el cierre del anterior y el alta del nuevo: el índice único impidió
            // el duplicado. Es un conflicto de concurrencia esperado, no un error del servidor: se revierte todo y se informa.
            await transaction.RollbackAsync();
            _logger.LogWarning(ex, "Conflicto de precio vigente al aplicar batch {BatchId}", batchId);
            throw new InvalidOperationException(MensajeConflictoPrecioLote);
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            _logger.LogError(ex, "Error al aplicar batch {BatchId}", batchId);
            throw;
        }
    }

    private const string MensajeOtroPeriodo =
        "No se puede: el cambio es anterior a una activación o desactivación de la dolarización y sus importes ya no " +
        "significan lo mismo. Corregí los precios manualmente.";

    /// <summary>N-03: el lote no se aplica si algún precio cambió desde la simulación.</summary>
    internal const string MensajeEventoListaSinBase =
        "No se puede revertir: este cambio sobre una lista es anterior a la corrección que separa la lista del precio base, y en " +
        "pesos no guardó el precio base anterior. Corregí a mano el precio base y el de la lista.";
    internal const string MensajeLoteDesactualizado = "Los precios cambiaron desde la simulación; volvé a simular.";

    internal const string MensajeQuitadosConVigenciaFutura =
        "Este lote quita productos de la lista, y quitarlos rige desde que se aplica: no admite una fecha de vigencia futura. " +
        "Aplicalo sin fecha, o armá los cambios con fecha futura en otra planilla sin quitar productos.";

    /// <summary>N-02: el lote no se deshace si algún precio que dejó cambió después de aplicarlo.</summary>
    internal const string MensajeLotePisado = "No se puede revertir: algún precio del lote cambió después de aplicarlo.";

    private sealed record PrecioVigenteDelLote(
        int Id, DateTime VigenciaDesde, decimal Precio, decimal Costo, decimal? PrecioUsd, decimal? CostoUsd);

    /// <summary>
    /// Precio vigente de cada producto y lista de los ítems del lote (el más reciente si hubiera más de uno). La consulta cruza
    /// con los ítems en la base: no arma una lista de ids, así que no depende del tamaño del lote.
    /// </summary>
    private async Task<Dictionary<(int ProductoId, int ListaId), PrecioVigenteDelLote>> LeerVigentesDelLoteAsync(int batchId)
    {
        var filas = await _context.ProductosPrecios.AsNoTracking()
            .Where(p => p.EsVigente && !p.IsDeleted
                        && _context.PriceChangeItems.Any(i => i.BatchId == batchId && !i.IsDeleted
                                                              && i.ProductoId == p.ProductoId && i.ListaId == p.ListaId))
            .Select(p => new { p.Id, p.ProductoId, p.ListaId, p.VigenciaDesde, p.Precio, p.Costo, p.PrecioUsd, p.CostoUsd })
            .ToListAsync();

        return filas
            .GroupBy(f => (f.ProductoId, f.ListaId))
            .ToDictionary(
                g => g.Key,
                g =>
                {
                    var f = g.OrderByDescending(x => x.VigenciaDesde).First();
                    return new PrecioVigenteDelLote(f.Id, f.VigenciaDesde, f.Precio, f.Costo, f.PrecioUsd, f.CostoUsd);
                });
    }

    /// <summary>
    /// True si el precio vigente es todavía el que leyó la simulación. En pesos se comparan precio y costo; en modo dolarizado, la
    /// referencia en dólares (una revaluación cambia los pesos sin que nadie haya tocado el precio). El costo cuenta porque el lote
    /// lo vuelve a escribir: con un costo cargado en el medio, aplicarlo lo pisaría.
    /// </summary>
    private static bool SigueComoEnLaSimulacion(PrecioVigenteDelLote vigente, PriceChangeItem item, bool dolarizado) =>
        dolarizado
            ? vigente.PrecioUsd == item.PrecioAnteriorUsd && vigente.CostoUsd == item.CostoUsd
            : vigente.Precio == item.PrecioAnterior && vigente.Costo == item.Costo;

    private static void ProyectarDesdeUsd(
        ProductoPrecioLista fila, decimal? precioUsd, decimal? costoUsd, ReferenciaMonetaria referencia)
    {
        fila.PrecioUsd = precioUsd
            ?? throw new InvalidOperationException("El lote no tiene referencia en dólares. Simulalo nuevamente.");
        fila.CostoUsd = costoUsd ?? 0m;
        fila.Precio = ConversionPrecios.APesos(fila.PrecioUsd.Value, referencia.Compra!.Value);
        fila.Costo = ConversionPrecios.APesos(fila.CostoUsd.Value, referencia.Compra.Value);
        fila.MargenValor = fila.Precio - fila.Costo;
    }

    private const string IndicePrecioVigente = "IX_ProductosPrecios_ProductoId_ListaId_Vigente";
    private const string MensajeConflictoCambioDirecto = "Otro usuario cambió el precio de un producto al mismo tiempo. Recargá e intentá de nuevo.";
    private const string MensajeConflictoPrecioLote = "Otro usuario cambió el precio de un producto del lote al mismo tiempo. Recargá e intentá de nuevo.";

    /// <summary>
    /// True solo si la excepción es una violación REAL de unicidad (SQL Server 2601/2627) del índice del precio vigente por
    /// producto y lista. Cualquier otro error de persistencia (FK, timeout, deadlock, otra unicidad) NO es este conflicto y se propaga.
    /// </summary>
    internal static bool EsViolacionIndicePrecioVigente(DbUpdateException ex)
    {
        for (Exception? actual = ex; actual != null; actual = actual.InnerException)
        {
            if (actual is SqlException sql)
            {
                return sql.Errors.Cast<SqlError>().Any(e =>
                    e.Number is 2601 or 2627 && e.Message.Contains(IndicePrecioVigente, StringComparison.OrdinalIgnoreCase));
            }
        }

        return false;
    }

    public async Task<PriceChangeBatch> RevertirBatchAsync(
        int batchId,
        string revertidoPor,
        byte[] rowVersion,
        string motivo)
    {
        LongitudTexto.Validar(motivo, 500, "El motivo de la reversión");
        var batch = await _context.PriceChangeBatches
            .Include(b => b.Items.Where(i => !i.IsDeleted))
            .FirstOrDefaultAsync(b => b.Id == batchId && !b.IsDeleted);

        if (batch == null)
            throw new InvalidOperationException($"Batch {batchId} no encontrado");

        if (batch.Estado != EstadoBatch.Aplicado)
            throw new InvalidOperationException(
                $"Solo se pueden revertir batches Aplicados (estado actual: {batch.Estado})");

        if (rowVersion == null || rowVersion.Length == 0)
            throw new InvalidOperationException("RowVersion es requerido para revertir el batch");

        _context.Entry(batch).Property(e => e.RowVersion).OriginalValue = rowVersion;

        using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            var referencia = await ReferenciaMonetaria.BloquearYLeerAsync(_context);
            if (!referencia.EsDeEstePeriodo(batch.EpocaMonetaria))
                throw new InvalidOperationException(MensajeOtroPeriodo);

            // Misma época no alcanza: cada precio vigente tiene que ser todavía el que dejó este lote. N-02: el control vale en
            // pesos y en dólares; antes solo se hacía en modo dolarizado y en pesos deshacer pisaba un precio cargado después.
            // Como en la reversión de un cambio directo (B6), un solo precio cambiado bloquea el lote entero: no hay reversión
            // parcial ni forzada.
            var vigentes = await _context.ProductosPrecios.AsNoTracking()
                .Where(p => p.BatchId == batchId && p.EsVigente && !p.IsDeleted)
                .ToListAsync();
            // PLA-002: un producto que el lote quitó de la lista no dejó un precio del lote. Tiene que seguir sin precio en la lista:
            // si alguien le cargó uno después, volver el anterior lo pisaría.
            var (agregados, quitados) = MovimientosDeLista(batch.AlcanceJson);
            var quitadosConPrecio = new HashSet<(int ProductoId, int ListaId)>();
            if (quitados.Count > 0)
            {
                var idsQuitados = quitados.ToList();
                var listasQuitados = batch.Items.Where(i => quitados.Contains(i.ProductoId)).Select(i => i.ListaId).Distinct().ToList();
                quitadosConPrecio = (await _context.ProductosPrecios.AsNoTracking()
                        .Where(p => p.EsVigente && !p.IsDeleted && idsQuitados.Contains(p.ProductoId) && listasQuitados.Contains(p.ListaId))
                        .Select(p => new { p.ProductoId, p.ListaId })
                        .ToListAsync())
                    .Select(p => (p.ProductoId, p.ListaId))
                    .ToHashSet();
            }
            var pisados = batch.Items.Where(i => i.Aplicado).Where(i => quitados.Contains(i.ProductoId)
                ? quitadosConPrecio.Contains((i.ProductoId, i.ListaId))
                : !vigentes.Any(v =>
                    v.ProductoId == i.ProductoId && v.ListaId == i.ListaId
                    && (referencia.Dolarizado
                        ? v.PrecioUsd == i.PrecioNuevoUsd && v.CostoUsd == (i.CostoUsd ?? 0m)
                        : v.Precio == i.PrecioNuevo && v.Costo == (i.Costo ?? 0m)))).ToList();
            if (pisados.Count > 0)
            {
                _logger.LogWarning(
                    "Reversión del batch {BatchId} rechazada por {User}: {Cantidad} precio(s) cambiaron después de aplicarlo",
                    batchId, revertidoPor, pisados.Count);
                throw new InvalidOperationException(
                    $"{MensajeLotePisado} {pisados.Count} precio(s) ya no son los que dejó el lote (por ejemplo " +
                    $"{pisados[0].ProductoCodigo}). Deshacerlo pisaría ese cambio: corregí esos precios a mano.");
            }

            var fechaReversion = DateTime.UtcNow;
            var now = DateTime.UtcNow;

            // Crear batch de reversión para auditoría
            var batchReversion = new PriceChangeBatch
            {
                Nombre = $"[REVERSIÓN] {batch.Nombre}",
                TipoCambio = batch.TipoCambio,
                TipoAplicacion = batch.TipoAplicacion == TipoAplicacion.Aumento 
                    ? TipoAplicacion.Disminucion 
                    : TipoAplicacion.Aumento,
                ValorCambio = batch.ValorCambio,
                AlcanceJson = AlcanceDeLaReversion(batch.AlcanceJson, batchId),
                ListasAfectadasJson = batch.ListasAfectadasJson,
                Estado = EstadoBatch.Aplicado,
                CantidadProductos = batch.CantidadProductos,
                SolicitadoPor = revertidoPor,
                FechaSolicitud = fechaReversion,
                AprobadoPor = revertidoPor,
                FechaAprobacion = fechaReversion,
                AplicadoPor = revertidoPor,
                FechaAplicacion = fechaReversion,
                FechaVigencia = fechaReversion,
                RequiereAutorizacion = false,
                BatchPadreId = batchId,
                Notas = $"Reversión del batch #{batchId}. Motivo: {motivo}",
                MotivoReversion = motivo,
                PorcentajePromedioCambio = -batch.PorcentajePromedioCambio
            };

            _context.PriceChangeBatches.Add(batchReversion);
            await _context.SaveChangesAsync(); // Obtener ID del nuevo batch

            var nuevosPrecios = new List<ProductoPrecioLista>();
            var itemsReversion = new List<PriceChangeItem>();

            foreach (var item in batch.Items.Where(i => i.Aplicado))
            {
                // Un producto quitado de la lista no dejó un precio del lote que cerrar: solo vuelve su precio anterior.
                if (!quitados.Contains(item.ProductoId))
                {
                    // Marcar precio actual (del batch) como no vigente. Si otro usuario lo reemplazó después del control de arriba
                    // (precio manual simultáneo), no queda nada que cerrar: se rechaza todo en vez de dejar dos vigentes o pisarlo.
                    var cerrados = await _context.ProductosPrecios
                        .Where(p => p.ProductoId == item.ProductoId
                                 && p.ListaId == item.ListaId
                                 && p.BatchId == batchId
                                 && p.EsVigente
                                 && !p.IsDeleted)
                        .ExecuteUpdateAsync(setters => setters
                            .SetProperty(p => p.EsVigente, false)
                            .SetProperty(p => p.VigenciaHasta, fechaReversion.AddSeconds(-1))
                            .SetProperty(p => p.UpdatedAt, now)
                            .SetProperty(p => p.UpdatedBy, revertidoPor));
                    if (cerrados != 1)
                        throw new InvalidOperationException(MensajeConflictoPrecioLote);
                }

                // Restaurar precio anterior. Un producto que el lote agregó no tenía precio en la lista: se lo vuelve a quitar
                // (la venta vuelve a cobrar el precio base).
                var nuevoPrecio = agregados.Contains(item.ProductoId) ? null : new ProductoPrecioLista
                {
                    ProductoId = item.ProductoId,
                    ListaId = item.ListaId,
                    VigenciaDesde = fechaReversion,
                    Costo = item.Costo ?? 0,
                    Precio = item.PrecioAnterior,
                    MargenValor = item.PrecioAnterior - (item.Costo ?? 0),
                    MargenPorcentaje = item.MargenAnterior ?? 0,
                    EsManual = false,
                    EsVigente = true,
                    BatchId = batchReversion.Id,
                    CreadoPor = revertidoPor,
                    Notas = $"Revertido desde batch #{batchId}: {motivo}"
                };

                if (nuevoPrecio != null)
                {
                    if (referencia.Dolarizado)
                        ProyectarDesdeUsd(nuevoPrecio, item.PrecioAnteriorUsd, item.CostoUsd, referencia);

                    nuevosPrecios.Add(nuevoPrecio);
                }

                // Crear item de reversión para el nuevo batch
                var itemReversion = new PriceChangeItem
                {
                    BatchId = batchReversion.Id,
                    ProductoId = item.ProductoId,
                    ListaId = item.ListaId,
                    ProductoCodigo = item.ProductoCodigo,
                    ProductoNombre = item.ProductoNombre,
                    PrecioAnterior = item.PrecioNuevo,  // El "anterior" es el precio que estamos revirtiendo
                    PrecioNuevo = item.PrecioAnterior,  // El "nuevo" es el precio original
                    DiferenciaValor = item.PrecioAnterior - item.PrecioNuevo,
                    DiferenciaPorcentaje = -item.DiferenciaPorcentaje,
                    Costo = item.Costo,
                    PrecioAnteriorUsd = item.PrecioNuevoUsd,
                    PrecioNuevoUsd = item.PrecioAnteriorUsd,
                    CostoUsd = item.CostoUsd,
                    MargenAnterior = item.MargenNuevo,
                    MargenNuevo = item.MargenAnterior,
                    Aplicado = true
                };

                itemsReversion.Add(itemReversion);

                // Marcar item original como revertido
                item.Revertido = true;
            }

            _context.ProductosPrecios.AddRange(nuevosPrecios);
            _context.PriceChangeItems.AddRange(itemsReversion);

            // Actualizar batch original
            batch.Estado = EstadoBatch.Revertido;
            batch.RevertidoPor = revertidoPor;
            batch.FechaReversion = fechaReversion;
            batch.MotivoReversion = motivo;

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            _logger.LogInformation(
                "Batch revertido exitosamente: {BatchId} por {User} - Motivo: {Motivo}. Batch de reversión: {BatchReversionId}",
                batchId, revertidoPor, motivo, batchReversion.Id);

            return batchReversion; // Retornar el batch de reversión para referencia
        }
        catch (DbUpdateException ex) when (EsViolacionIndicePrecioVigente(ex))
        {
            await transaction.RollbackAsync();
            _logger.LogWarning(ex, "Conflicto de precio vigente al revertir batch {BatchId}", batchId);
            throw new InvalidOperationException(MensajeConflictoPrecioLote);
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            _logger.LogError(ex, "Error al revertir batch {BatchId}", batchId);
            throw;
        }
    }

    #endregion

    #region Reportes y Estadísticas

    public async Task<List<PriceChangeBatch>> GetBatchesAsync(
        EstadoBatch? estado = null,
        DateTime? fechaDesde = null,
        DateTime? fechaHasta = null,
        int skip = 0,
        int take = 50)
    {
        var query = _context.PriceChangeBatches
            .AsNoTracking()
            .Where(b => !b.IsDeleted)
            .AsQueryable();

        if (estado.HasValue)
            query = query.Where(b => b.Estado == estado.Value);

        if (fechaDesde.HasValue)
            query = query.Where(b => b.FechaSolicitud >= fechaDesde.Value);

        if (fechaHasta.HasValue)
            query = query.Where(b => b.FechaSolicitud <= fechaHasta.Value);

        return await query
            .OrderByDescending(b => b.FechaSolicitud)
            .Skip(skip)
            .Take(take)
            .ToListAsync();
    }

    public async Task<Dictionary<string, object>> GetEstadisticasBatchAsync(int batchId)
    {
        var batch = await _context.PriceChangeBatches
            .AsNoTracking()
            .Include(b => b.Items.Where(i => !i.IsDeleted))
            .FirstOrDefaultAsync(b => b.Id == batchId && !b.IsDeleted);

        if (batch == null)
            return new Dictionary<string, object>();

        var stats = new Dictionary<string, object>
        {
            ["TotalItems"] = batch.Items.Count,
            ["ItemsAplicados"] = batch.Items.Count(i => i.Aplicado),
            ["ItemsRevertidos"] = batch.Items.Count(i => i.Revertido),
            ["ItemsConAdvertencia"] = batch.Items.Count(i => i.TieneAdvertencia),
            ["PorcentajePromedioCambio"] = batch.PorcentajePromedioCambio ?? 0,
            ["AumentoMaximo"] = batch.Items.Max(i => i.DiferenciaPorcentaje),
            ["AumentoMinimo"] = batch.Items.Min(i => i.DiferenciaPorcentaje),
            ["DiferenciaTotal"] = batch.Items.Sum(i => i.DiferenciaValor)
        };

        return stats;
    }

    public async Task<byte[]> ExportarHistorialPreciosAsync(
        List<int> productoIds,
        DateTime fechaDesde,
        DateTime fechaHasta)
    {
        if (productoIds == null || productoIds.Count == 0)
            return Array.Empty<byte>();

        if (fechaHasta < fechaDesde)
            throw new ArgumentException("fechaHasta debe ser mayor o igual a fechaDesde");

        var precios = await _context.ProductosPrecios
            .AsNoTracking()
            .Include(p => p.Producto)
            .Include(p => p.Lista)
            .Include(p => p.Batch)
            .Where(p => productoIds.Contains(p.ProductoId)
                     && !p.IsDeleted
                     && !p.Producto.IsDeleted
                     && !p.Lista.IsDeleted
                     && p.VigenciaDesde <= fechaHasta
                     && (p.VigenciaHasta == null || p.VigenciaHasta >= fechaDesde))
            .OrderBy(p => p.Producto.Codigo)
            .ThenBy(p => p.Lista.Orden)
            .ThenByDescending(p => p.VigenciaDesde)
            .ToListAsync();

        using var workbook = new XLWorkbook();
        var worksheet = workbook.Worksheets.Add("HistorialPrecios");

        worksheet.Cell(1, 1).Value = "ProductoId";
        worksheet.Cell(1, 2).Value = "Codigo";
        worksheet.Cell(1, 3).Value = "Producto";
        worksheet.Cell(1, 4).Value = "Lista";
        worksheet.Cell(1, 5).Value = "VigenciaDesde";
        worksheet.Cell(1, 6).Value = "VigenciaHasta";
        worksheet.Cell(1, 7).Value = "Precio";
        worksheet.Cell(1, 8).Value = "Costo";
        worksheet.Cell(1, 9).Value = "Margen%";
        worksheet.Cell(1, 10).Value = "EsVigente";
        worksheet.Cell(1, 11).Value = "EsManual";
        worksheet.Cell(1, 12).Value = "BatchId";
        worksheet.Cell(1, 13).Value = "Batch";
        worksheet.Cell(1, 14).Value = "Notas";

        var headerRange = worksheet.Range("A1:N1");
        headerRange.Style.Font.Bold = true;
        headerRange.Style.Fill.BackgroundColor = XLColor.LightBlue;

        int row = 2;
        foreach (var p in precios)
        {
            worksheet.Cell(row, 1).Value = p.ProductoId;
            worksheet.Cell(row, 2).Value = p.Producto?.Codigo ?? p.ProductoId.ToString();
            worksheet.Cell(row, 3).Value = p.Producto?.Nombre ?? string.Empty;
            worksheet.Cell(row, 4).Value = p.Lista?.Nombre ?? p.ListaId.ToString();
            worksheet.Cell(row, 5).Value = p.VigenciaDesde;
            worksheet.Cell(row, 6).Value = p.VigenciaHasta;
            worksheet.Cell(row, 7).Value = p.Precio;
            // D-15: sin costo registrado no se escribe un costo ni un margen en cero.
            if (p.Costo > 0)
            {
                worksheet.Cell(row, 8).Value = p.Costo;
                worksheet.Cell(row, 9).Value = p.MargenPorcentaje;
            }
            else
            {
                worksheet.Cell(row, 8).Value = "Sin costo registrado";
            }
            worksheet.Cell(row, 10).Value = p.EsVigente;
            worksheet.Cell(row, 11).Value = p.EsManual;
            worksheet.Cell(row, 12).Value = p.BatchId;
            worksheet.Cell(row, 13).Value = p.Batch?.Nombre ?? string.Empty;
            worksheet.Cell(row, 14).Value = p.Notas ?? string.Empty;
            row++;
        }

        if (row > 2)
        {
            worksheet.Range($"E2:F{row - 1}").Style.DateFormat.Format = "yyyy-MM-dd HH:mm:ss";
            worksheet.Range($"G2:H{row - 1}").Style.NumberFormat.Format = "$#,##0.00";
            worksheet.Range($"I2:I{row - 1}").Style.NumberFormat.Format = "0.00";
        }

        worksheet.Columns().AdjustToContents();

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    #endregion

    #region Validaciones y Utilidades

    public async Task<(bool esValido, string? mensaje)> ValidarMargenMinimoAsync(
        decimal precio,
        decimal costo,
        int listaId)
    {
        // Obtener margen mínimo de la lista de precios
        var lista = await _context.ListasPrecios
            .AsNoTracking()
            .FirstOrDefaultAsync(l => l.Id == listaId && !l.IsDeleted);
        var margenMinimo = lista?.MargenMinimoPorcentaje ?? 10.0m;

        var margen = CalcularMargen(precio, costo);

        if (margen < margenMinimo)
        {
            return (false, $"El margen {margen:F2}% es inferior al mínimo permitido ({margenMinimo}%)");
        }

        return (true, null);
    }

    public decimal CalcularMargen(decimal precio, decimal costo)
    {
        if (costo <= 0)
            return 0;

        return ((precio - costo) / costo) * 100;
    }

    public decimal AplicarRedondeo(decimal precio, string? reglaRedondeo = null)
    {
        if (string.IsNullOrWhiteSpace(reglaRedondeo))
        {
            // Redondeo por defecto a centena
            return Math.Round(precio / 100) * 100;
        }

        return reglaRedondeo.ToLower() switch
        {
            "ninguno" => precio,
            "unidad" => Math.Round(precio, 0),
            "decena" => Math.Round(precio / 10) * 10,
            "centena" => Math.Round(precio / 100) * 100,
            _ => Math.Round(precio / 100) * 100 // Default a centena
        };
    }

    #endregion
}
