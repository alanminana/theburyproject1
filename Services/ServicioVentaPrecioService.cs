using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Auditoria;
using TheBuryProject.Services.Interfaces;

namespace TheBuryProject.Services
{
    public class ServicioVentaPrecioService : IServicioVentaPrecioService
    {
        private readonly AppDbContext _context;
        private readonly ISeguridadAuditoriaService? _auditoria;

        public ServicioVentaPrecioService(AppDbContext context, ISeguridadAuditoriaService? auditoria = null)
        {
            _context = context;
            _auditoria = auditoria;
        }

        // B-6 (R10): el cambio de precios de los servicios deja el valor de antes y el de después.
        public const string ModuloAuditoria = "configuracion";
        public const string AccionAuditoria = "PreciosServiciosVenta";

        private static readonly CampoAuditado[] Campos =
        [
            new(nameof(ServicioVentaPrecio.Precio), "Precio al cliente", FormatoAuditoria.Pesos),
            new(nameof(ServicioVentaPrecio.Costo), "Costo", FormatoAuditoria.Pesos),
            new(nameof(ServicioVentaPrecio.Activo), "Se ofrece", FormatoAuditoria.SiNo),
        ];

        public Task<IReadOnlyList<ServicioVentaPrecioInfo>> ListarAsync() =>
            ServiciosVentaPrecios.ListarAsync(_context);

        public async Task GuardarAsync(IEnumerable<ServicioVentaPrecioComando> comandos)
        {
            var lista = comandos.ToList();

            foreach (var c in lista)
            {
                if (!Enum.IsDefined(c.Tipo))
                    throw new InvalidOperationException("Tipo de servicio inválido.");
                if (c.Precio < 0m)
                    throw new InvalidOperationException($"El precio de «{c.Tipo.NombreVisible()}» no puede ser negativo.");
                if (c.Precio > Validation.MontoArgentinoAttribute.Maximo)
                    throw new InvalidOperationException($"El precio de «{c.Tipo.NombreVisible()}» no puede superar 20.000.000.");
                if (c.Costo < 0m)
                    throw new InvalidOperationException($"El costo de «{c.Tipo.NombreVisible()}» no puede ser negativo.");
                if (c.Costo > Validation.MontoArgentinoAttribute.Maximo)
                    throw new InvalidOperationException($"El costo de «{c.Tipo.NombreVisible()}» no puede superar 20.000.000.");
            }

            var duplicado = lista.GroupBy(c => c.Tipo).FirstOrDefault(g => g.Count() > 1);
            if (duplicado != null)
                throw new InvalidOperationException($"«{duplicado.Key.NombreVisible()}» está repetido.");

            var existentes = await _context.ServiciosVentaPrecios
                .Where(s => !s.IsDeleted)
                .ToDictionaryAsync(s => s.Tipo);

            var renglones = new List<string?>();
            foreach (var c in lista)
            {
                var precio = Math.Round(c.Precio, 2, MidpointRounding.AwayFromZero);
                var costo = Math.Round(c.Costo, 2, MidpointRounding.AwayFromZero);
                if (existentes.TryGetValue(c.Tipo, out var fila))
                {
                    fila.Precio = precio;
                    fila.Costo = costo;
                    fila.Activo = c.Activo;
                    renglones.Add(DiferenciasAuditoria.Renglon(c.Tipo.NombreVisible(), DiferenciasAuditoria.Cambios(_context.Entry(fila), Campos)));
                }
                else if (precio != 0m || costo != 0m || !c.Activo)
                {
                    // Sin fila valía 0, sin costo y se ofrecía: el cambio es contra eso.
                    renglones.Add(DiferenciasAuditoria.Renglon(c.Tipo.NombreVisible(), DiferenciasAuditoria.Unir(
                    [
                        DiferenciasAuditoria.Cambio(Campos[0], 0m, precio),
                        DiferenciasAuditoria.Cambio(Campos[1], 0m, costo),
                        DiferenciasAuditoria.Cambio(Campos[2], true, c.Activo),
                    ])));
                    // CFG-UX-01 B: un servicio sin fila vale 0, sin costo y activo (ListarAsync). Guardar la pantalla sin
                    // cambios no crea filas con ese mismo valor: antes aparecían en «Precios en dólares» como si se hubieran cargado.
                    _context.ServiciosVentaPrecios.Add(new ServicioVentaPrecio
                    {
                        Tipo = c.Tipo,
                        Precio = precio,
                        Costo = costo,
                        Activo = c.Activo
                    });
                }
            }

            if (_auditoria != null && DiferenciasAuditoria.Unir(renglones) is { } cambios)
                _auditoria.AgregarEvento(ModuloAuditoria, AccionAuditoria, "Precios de servicios",
                    DiferenciasAuditoria.Detalle("Cambió los precios de los servicios", cambios));

            await _context.SaveChangesAsync();
        }
    }

    /// <summary>
    /// Lectura compartida de los precios globales: la usan la administración y VentaService
    /// (que resuelve el precio server-side al guardar y al calcular el preview).
    /// </summary>
    internal static class ServiciosVentaPrecios
    {
        public static async Task<IReadOnlyList<ServicioVentaPrecioInfo>> ListarAsync(AppDbContext context)
        {
            var filas = await context.ServiciosVentaPrecios
                .AsNoTracking()
                .Where(s => !s.IsDeleted)
                .ToDictionaryAsync(s => s.Tipo);

            return TipoServicioVentaExtensions.Todos
                .Select(t => filas.TryGetValue(t, out var f)
                    ? new ServicioVentaPrecioInfo(t, f.Precio, f.Activo, f.Costo, f.PrecioUsd, f.CostoUsd)
                    : new ServicioVentaPrecioInfo(t, 0m, true))
                .ToList();
        }

        /// <summary>
        /// Precio a cobrar del servicio. Lanza si el tipo no es un servicio válido para el uso pedido
        /// (envío vs armado) o si está desactivado.
        /// </summary>
        public static async Task<decimal> ObtenerPrecioAsync(AppDbContext context, TipoServicioVenta tipo)
        {
            if (!Enum.IsDefined(tipo))
                throw new InvalidOperationException("Tipo de servicio inválido.");

            var fila = await context.ServiciosVentaPrecios
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.Tipo == tipo && !s.IsDeleted);

            if (fila is { Activo: false })
                throw new InvalidOperationException($"«{tipo.NombreVisible()}» no está disponible.");

            return fila?.Precio ?? 0m;
        }

        /// <summary>
        /// Costo estándar (para el negocio) del servicio, para congelar el snapshot en la venta. 0 si no está
        /// configurado. No valida Activo: el costo de un servicio ya vendido no depende de que siga ofrecido.
        /// </summary>
        public static async Task<decimal> ObtenerCostoAsync(AppDbContext context, TipoServicioVenta tipo)
        {
            var costo = await context.ServiciosVentaPrecios
                .AsNoTracking()
                .Where(s => s.Tipo == tipo && !s.IsDeleted)
                .Select(s => (decimal?)s.Costo)
                .FirstOrDefaultAsync();

            return costo ?? 0m;
        }
    }
}
