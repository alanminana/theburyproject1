using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Tests.E2ESeeding
{
    /// <summary>
    /// Datos SINTÉTICOS para las capturas del centro de ayuda (<c>e2e-ayuda/</c>, <c>npm run ayuda:capturas</c>):
    /// <list type="bullet">
    /// <item>una cotización oficial y una blue automáticas y una consulta retenida por variación, para que la pantalla Moneda y cotizaciones y el
    /// encabezado muestren sus estados;</item>
    /// <item>dos proveedores, dos órdenes de compra, tres productos (uno con stock bajo y uno agotado), sus alertas y tres movimientos, para que
    /// Proveedores, Órdenes de compra e Inventario no salgan vacíos. Las fechas son fijas: dos corridas dan las mismas capturas.</item>
    /// </list>
    /// Inserta filas directamente, marcadas con <see cref="Marca"/> en <c>CreatedBy</c> / <c>Usuario</c> (y <see cref="Codigo"/> en los códigos),
    /// y las reemplaza en cada corrida. Solo corre sobre una base de previsualización (<c>*_Preview</c>) o la base efímera del CI, en un servidor
    /// local.
    /// </summary>
    public static class AyudaCapturasE2ESeeder
    {
        public const string Marca = "ayuda-capturas";
        public const string Codigo = "AYUDACAP";
        public const decimal OficialCompra = 1245m;
        public const decimal OficialVenta = 1295m;
        public const decimal BlueCompra = 1310m;
        public const decimal RetenidaCompra = 1520m;

        /// <summary>CUIT con dígito verificador válido y forma de prueba (ceros), para no coincidir con uno real.</summary>
        private static readonly (string Cuit, string RazonSocial, string Ciudad)[] Proveedores =
        [
            ("30000000007", "Distribuidora Ejemplo S.A.", "Córdoba"),
            ("30000000015", "Mayorista de Prueba S.R.L.", "Rosario"),
        ];

        private static readonly (string Codigo, string Nombre, decimal Stock, decimal Minimo, decimal Costo, decimal Precio)[] Productos =
        [
            ($"{Codigo}-01", "Heladera No Frost 360 L (ejemplo)", 2m, 5m, 650000m, 980000m),
            ($"{Codigo}-02", "Lavarropas automático 8 kg (ejemplo)", 0m, 3m, 520000m, 790000m),
            ($"{Codigo}-03", "Ventilador de pie 20 pulgadas (ejemplo)", 40m, 10m, 45000m, 72000m),
        ];

        /// <summary>Hora comercial de Argentina (UTC−3) de un día de diciembre de 2026, fija para que las capturas no cambien.</summary>
        private static DateTime Dia(int dia, int hora) => new(2026, 12, dia, hora + 3, 0, 0, DateTimeKind.Utc);

        /// <summary>Null si la conexión es apta; si no, el motivo. Nunca una base con datos reales.</summary>
        public static string? MotivoParaNoSembrar(string connectionString, bool enCi)
        {
            var datos = new SqlConnectionStringBuilder(connectionString);
            var local = Regex.IsMatch(datos.DataSource, @"^(?i)(\(localdb\)\\.+|(\.|localhost|127\.0\.0\.1|\(local\))(\\[^,]+)?(,\d+)?)$");
            if (!local)
                return $"el servidor '{datos.DataSource}' no es local.";
            if (!datos.InitialCatalog.EndsWith("_Preview", StringComparison.Ordinal) && !enCi)
                return $"la base '{datos.InitialCatalog}' no es de previsualización (*_Preview) ni la efímera del CI.";
            return null;
        }

        public static async Task SembrarAsync(AppDbContext db)
        {
            await LimpiarAsync(db);
            var ahora = DateTime.UtcNow;

            db.CotizacionesDolar.AddRange(
                Automatica(TipoDolar.Oficial, OficialCompra, OficialVenta, ahora.AddMinutes(-40)),
                Automatica(TipoDolar.Blue, BlueCompra, BlueCompra + 20m, ahora.AddMinutes(-40)));

            db.IntentosActualizacionDolar.Add(new DolarActualizacionIntento
            {
                FechaUtc = ahora.AddMinutes(-10),
                Fuente = FuenteCotizacionDolar.DolarApi,
                Disparador = DisparadorActualizacionDolar.Programada,
                Usuario = Marca,
                Resultado = ResultadoActualizacionDolar.Rechazada,
                Mensaje = $"El oficial comprador recibido ($ 1.520,00) varía 22,09 % respecto de $ 1.245,00 y supera el límite de 15 %. No se aplicó: requiere confirmación.",
                CompraRecibida = RetenidaCompra,
                VentaRecibida = RetenidaCompra + 50m,
                FechaDatoRecibidaUtc = ahora.AddMinutes(-12),
                VariacionPorcentaje = 22.09m
            });
            await db.SaveChangesAsync();

            await SembrarComprasEInventarioAsync(db);
        }

        private static async Task SembrarComprasEInventarioAsync(AppDbContext db)
        {
            var categoria = new Categoria { Codigo = Codigo, Nombre = "Electrodomésticos (ejemplo)", Activo = true, CreatedBy = Marca };
            var marca = new Marca { Codigo = Codigo, Nombre = "Marca de ejemplo", Activo = true, CreatedBy = Marca };
            db.AddRange(categoria, marca);
            var proveedores = Proveedores.Select(p => new Proveedor
            {
                // Con dirección y sin teléfono, para que Calidad de datos no los marque «por completar» en la captura.
                Cuit = p.Cuit, RazonSocial = p.RazonSocial, Direccion = "Calle de ejemplo 100", Ciudad = p.Ciudad,
                Provincia = p.Ciudad == "Córdoba" ? "Córdoba" : "Santa Fe", Email = $"{p.Cuit}@example.invalid", Activo = true, CreatedBy = Marca,
                CreatedAt = Dia(1, 9)
            }).ToList();
            db.Proveedores.AddRange(proveedores);
            await db.SaveChangesAsync();

            var productos = Productos.Select(p => new Producto
            {
                Codigo = p.Codigo, Nombre = p.Nombre, CategoriaId = categoria.Id, MarcaId = marca.Id, PrecioCompra = p.Costo, PrecioVenta = p.Precio,
                PorcentajeIVA = 21m, StockActual = p.Stock, StockMinimo = p.Minimo, UnidadMedida = "UN", Activo = true, CreatedBy = Marca,
                CreatedAt = Dia(1, 9)
            }).ToList();
            db.Productos.AddRange(productos);
            await db.SaveChangesAsync();
            var (heladera, lavarropas, ventilador) = (productos[0], productos[1], productos[2]);

            var enviada = Orden("OC-2026-0901", proveedores[0], EstadoOrdenCompra.Enviada, Dia(10, 11), new DateTime(2027, 3, 1, 15, 0, 0, DateTimeKind.Utc), (heladera, 6));
            var borrador = Orden("OC-2026-0902", proveedores[1], EstadoOrdenCompra.Borrador, Dia(15, 16), null, (lavarropas, 4), (ventilador, 10));
            db.OrdenesCompra.AddRange(enviada, borrador);
            await db.SaveChangesAsync();

            // Las mismas alertas que generaría AlertaStockService para esos stocks (así el servicio automático no agrega otras).
            db.AlertasStock.AddRange(
                Alerta(heladera, TipoAlertaStock.StockBajo, PrioridadAlerta.Media,
                    $"El producto '{heladera.Nombre}' tiene stock bajo. Stock actual: 2, Mínimo: 5", Dia(20, 8)),
                Alerta(lavarropas, TipoAlertaStock.StockAgotado, PrioridadAlerta.Critica,
                    $"CRÍTICO: El producto '{lavarropas.Nombre}' está AGOTADO. Stock actual: 0", Dia(21, 18)));

            db.MovimientosStock.AddRange(
                Movimiento(ventilador, TipoMovimiento.Entrada, 30m, 10m, "Remito 0001-00004512", "Compra al proveedor", Dia(5, 10)),
                Movimiento(lavarropas, TipoMovimiento.Salida, 1m, 1m, "Venta de ejemplo", "Venta", Dia(21, 17)),
                Movimiento(heladera, TipoMovimiento.Ajuste, 1m, 3m, "Conteo de fin de mes", "Conteo físico", Dia(20, 7)));
            await db.SaveChangesAsync();
        }

        private static OrdenCompra Orden(string numero, Proveedor proveedor, EstadoOrdenCompra estado, DateTime emision, DateTime? entrega,
            params (Producto Producto, int Cantidad)[] items)
        {
            var detalles = items.Select(i => new OrdenCompraDetalle
            {
                ProductoId = i.Producto.Id, Cantidad = i.Cantidad, PrecioUnitario = i.Producto.PrecioCompra, PorcentajeIVA = 21m,
                Subtotal = i.Producto.PrecioCompra * i.Cantidad, IvaImporte = Math.Round(i.Producto.PrecioCompra * i.Cantidad * 0.21m, 2),
                CreatedBy = Marca, CreatedAt = emision
            }).ToList();
            var subtotal = detalles.Sum(d => d.Subtotal);
            var iva = detalles.Sum(d => d.IvaImporte);
            return new OrdenCompra
            {
                Numero = numero, ProveedorId = proveedor.Id, Estado = estado, FechaEmision = emision, FechaEntregaEstimada = entrega,
                Subtotal = subtotal, Iva = iva, Total = subtotal + iva, Detalles = detalles, CreatedBy = Marca, CreatedAt = emision
            };
        }

        private static AlertaStock Alerta(Producto producto, TipoAlertaStock tipo, PrioridadAlerta prioridad, string mensaje, DateTime fecha) => new()
        {
            ProductoId = producto.Id, Tipo = tipo, Prioridad = prioridad, Estado = EstadoAlerta.Pendiente, Mensaje = mensaje,
            StockActual = producto.StockActual, StockMinimo = producto.StockMinimo,
            CantidadSugeridaReposicion = producto.StockMinimo * 3 - producto.StockActual, FechaAlerta = fecha,
            NotificacionUrgente = tipo == TipoAlertaStock.StockAgotado, CreatedBy = Marca, CreatedAt = fecha
        };

        /// <summary>
        /// Un movimiento que deja el stock en el valor sembrado del producto. La pantalla muestra quién lo hizo: va a nombre del administrador de
        /// la base sintética (se limpia por producto, no por la marca).
        /// </summary>
        private static MovimientoStock Movimiento(Producto producto, TipoMovimiento tipo, decimal cantidad, decimal anterior, string referencia,
            string motivo, DateTime fecha) => new()
        {
            ProductoId = producto.Id, Tipo = tipo, Cantidad = cantidad, StockAnterior = anterior, StockNuevo = producto.StockActual,
            CostoUnitarioAlMomento = producto.PrecioCompra, CostoTotalAlMomento = producto.PrecioCompra * cantidad, Referencia = referencia,
            Motivo = motivo, CreatedBy = "administrador", CreatedAt = fecha
        };

        public static async Task LimpiarAsync(AppDbContext db)
        {
            db.CotizacionesDolar.RemoveRange(await db.CotizacionesDolar.Where(c => c.CreatedBy == Marca).ToListAsync());
            db.IntentosActualizacionDolar.RemoveRange(await db.IntentosActualizacionDolar.Where(i => i.Usuario == Marca).ToListAsync());

            // Lo que haya quedado de una corrida anterior, aunque la pantalla lo haya tocado (otra alerta, otro movimiento): todo cuelga de
            // los productos y los proveedores marcados.
            var productos = await db.Productos.IgnoreQueryFilters().Where(p => p.Codigo.StartsWith(Codigo)).Select(p => p.Id).ToListAsync();
            var proveedores = await db.Proveedores.IgnoreQueryFilters().Where(p => p.CreatedBy == Marca).Select(p => p.Id).ToListAsync();
            db.MovimientosStock.RemoveRange(await db.MovimientosStock.IgnoreQueryFilters().Where(m => productos.Contains(m.ProductoId)).ToListAsync());
            db.AlertasStock.RemoveRange(await db.AlertasStock.IgnoreQueryFilters().Where(a => productos.Contains(a.ProductoId)).ToListAsync());
            var ordenes = await db.OrdenesCompra.IgnoreQueryFilters().Include(o => o.Detalles)
                .Where(o => proveedores.Contains(o.ProveedorId)).ToListAsync();
            db.RemoveRange(ordenes.SelectMany(o => o.Detalles));
            db.OrdenesCompra.RemoveRange(ordenes);
            await db.SaveChangesAsync();
            db.Productos.RemoveRange(await db.Productos.IgnoreQueryFilters().Where(p => productos.Contains(p.Id)).ToListAsync());
            db.Proveedores.RemoveRange(await db.Proveedores.IgnoreQueryFilters().Where(p => proveedores.Contains(p.Id)).ToListAsync());
            await db.SaveChangesAsync();
            db.Categorias.RemoveRange(await db.Categorias.IgnoreQueryFilters().Where(c => c.Codigo == Codigo).ToListAsync());
            db.Marcas.RemoveRange(await db.Marcas.IgnoreQueryFilters().Where(m => m.Codigo == Codigo).ToListAsync());
            await db.SaveChangesAsync();
        }

        private static DolarCotizacion Automatica(TipoDolar tipo, decimal compra, decimal venta, DateTime fechaDatoUtc) => new()
        {
            Tipo = tipo,
            Fuente = FuenteCotizacionDolar.DolarApi,
            Origen = OrigenCotizacionDolar.Automatica,
            Compra = compra,
            Venta = venta,
            FechaDatoUtc = fechaDatoUtc,
            RegistradaUtc = fechaDatoUtc.AddMinutes(2),
            UltimaVerificacionUtc = fechaDatoUtc.AddMinutes(30),
            CreatedBy = Marca
        };
    }
}
