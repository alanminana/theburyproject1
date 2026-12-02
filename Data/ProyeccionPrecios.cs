using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using TheBuryProject.Models.Base;
using TheBuryProject.Models.Entities;
using TheBuryProject.Services.Moneda;

namespace TheBuryProject.Data
{
    /// <summary>La escritura de precios no es coherente con el estado monetario. No se guardó nada.</summary>
    public sealed class ProyeccionPreciosException(string mensaje) : InvalidOperationException(mensaje);

    /// <summary>
    /// Punto único por el que pasa toda escritura de precios y costos hecha con EF. Mantiene el invariante del modo
    /// dolarizado: <c>pesos = redondear(USD × cotización aplicada)</c>.
    /// <list type="bullet">
    /// <item>Si cambia la referencia en USD, los pesos se derivan de ella.</item>
    /// <item>Si solo cambian los pesos (pantallas que cargan pesos), se deriva el USD, y quien escribe debe declarar con
    /// qué cotización vio los importes: un formulario viejo no puede convertirse en un precio nuevo en silencio.</item>
    /// <item>En modo pesos no se admiten referencias en USD y no cambia ningún valor.</item>
    /// </list>
    /// <c>ExecuteUpdate</c> y SQL directo no pasan por acá: no pueden tocar columnas de precio (hay una prueba).
    /// </summary>
    internal static class ProyeccionPrecios
    {
        public const string CampoToken = "TokenMonetario";
        public const string EncabezadoToken = "X-Token-Monetario";

        private const string MensajeToken =
            "La cotización aplicada o el modo monetario cambiaron desde que abriste la pantalla. " +
            "No se guardó nada: recargá la página, revisá los importes y volvé a guardar.";

        internal sealed record Par(string Pesos, string Usd);

        internal static readonly IReadOnlyDictionary<Type, Par[]> Pares = new Dictionary<Type, Par[]>
        {
            [typeof(Producto)] =
            [
                new(nameof(Producto.PrecioCompra), nameof(Producto.PrecioCompraUsd)),
                new(nameof(Producto.CostoEnvio), nameof(Producto.CostoEnvioUsd)),
                new(nameof(Producto.PercepcionesCompra), nameof(Producto.PercepcionesCompraUsd)),
                new(nameof(Producto.OtrosCostosCompra), nameof(Producto.OtrosCostosCompraUsd)),
                new(nameof(Producto.PrecioVenta), nameof(Producto.PrecioVentaUsd))
            ],
            [typeof(ProductoPrecioLista)] =
            [
                new(nameof(ProductoPrecioLista.Precio), nameof(ProductoPrecioLista.PrecioUsd)),
                new(nameof(ProductoPrecioLista.Costo), nameof(ProductoPrecioLista.CostoUsd))
            ],
            [typeof(ServicioVentaPrecio)] =
            [
                new(nameof(ServicioVentaPrecio.Precio), nameof(ServicioVentaPrecio.PrecioUsd)),
                new(nameof(ServicioVentaPrecio.Costo), nameof(ServicioVentaPrecio.CostoUsd))
            ]
        };

        public sealed record Pendiente(List<EntityEntry> Precios, List<EntityEntry> Historiales)
        {
            public bool Vacio => Precios.Count == 0 && Historiales.Count == 0;
        }

        public static Pendiente Detectar(AppDbContext context)
        {
            var precios = new List<EntityEntry>();
            var historiales = new List<EntityEntry>();

            foreach (var entry in context.ChangeTracker.Entries())
            {
                if (entry.State == EntityState.Added
                    && entry.Entity is PrecioHistorico or CambioPrecioEvento or PriceChangeBatch)
                {
                    historiales.Add(entry);
                    continue;
                }

                if (entry.State is not (EntityState.Added or EntityState.Modified)
                    || !Pares.TryGetValue(entry.Metadata.ClrType, out var pares))
                    continue;

                if (entry.State == EntityState.Added
                    || pares.Any(p => entry.Property(p.Pesos).IsModified || entry.Property(p.Usd).IsModified))
                    precios.Add(entry);
            }

            return new Pendiente(precios, historiales);
        }

        public static async Task AplicarAsync(
            AppDbContext context, Pendiente pendiente, Func<string?> tokenDeclarado, CancellationToken cancellationToken)
        {
            await MonedaBloqueo.TomarAsync(context, MonedaBloqueo.Precios, exclusivo: false, cancellationToken);
            var referencia = await ReferenciaMonetaria.LeerAsync(context, cancellationToken);

            if (referencia.Epoca > 0)
                MarcarPeriodo(pendiente.Historiales, referencia.Epoca);

            if (pendiente.Precios.Count == 0)
                return;

            if (!referencia.Dolarizado)
            {
                VerificarModoPesos(pendiente.Precios, tokenDeclarado);
                return;
            }

            var persistidos = await LeerPersistidosAsync(context, pendiente.Precios, cancellationToken);
            var tokenVerificado = false;

            foreach (var entry in pendiente.Precios)
            {
                var nuevo = entry.State == EntityState.Added;
                object? persistido = null;
                if (!nuevo && !persistidos.TryGetValue((entry.Metadata.ClrType, IdDe(entry)), out persistido))
                    throw new ProyeccionPreciosException("El registro de precio ya no existe. Recargá la página.");

                var derivoDesdeUsd = false;
                foreach (var par in Pares[entry.Metadata.ClrType])
                {
                    var pesos = entry.Property(par.Pesos);
                    var usd = entry.Property(par.Usd);

                    // Solo cuenta lo que EF va a escribir: en una entidad adjunta a medias, lo no enviado queda en su
                    // valor predeterminado y no es un cambio.
                    var pesosEnviado = nuevo || pesos.IsModified;
                    var usdEnviado = nuevo || usd.IsModified;
                    if (!pesosEnviado && !usdEnviado)
                        continue;

                    var pesosActual = (decimal)pesos.CurrentValue!;
                    var usdActual = (decimal?)usd.CurrentValue;
                    var pesosBase = persistido == null ? (decimal?)null : Valor(persistido, par.Pesos);
                    var usdBase = persistido == null ? null : ValorOpcional(persistido, par.Usd);

                    var cambioUsd = usdEnviado && usdActual.HasValue && usdActual != usdBase;
                    var cambioPesos = nuevo || (pesosEnviado && pesosActual != pesosBase);

                    if (cambioUsd)
                    {
                        var referenciaUsd = decimal.Round(
                            usdActual!.Value, ConversionPrecios.DecimalesUsd, MidpointRounding.AwayFromZero);
                        var proyectado = ConversionPrecios.APesos(referenciaUsd, referencia.Compra!.Value);
                        var pesosSinIndicar = nuevo && pesosActual == 0m;

                        if (referenciaUsd < 0m)
                            throw new ProyeccionPreciosException("Un precio o costo en dólares no puede ser negativo.");
                        if (cambioPesos && !pesosSinIndicar && pesosActual != proyectado)
                            throw new ProyeccionPreciosException(
                                "El importe en pesos no coincide con la referencia en dólares a la cotización aplicada. " + MensajeToken);

                        EscribirPar(entry, pesos, proyectado, usd, referenciaUsd);
                        derivoDesdeUsd = true;
                    }
                    else if (cambioPesos)
                    {
                        // La base guarda pesos al centavo: se redondea acá para que la referencia corresponda a lo guardado.
                        pesosActual = decimal.Round(pesosActual, ConversionPrecios.DecimalesPesos, MidpointRounding.AwayFromZero);

                        // Un cero nuevo (campo sin usar) no es un importe ingresado por nadie.
                        if (!(nuevo && pesosActual == 0m) && !tokenVerificado)
                        {
                            if (!string.Equals(tokenDeclarado(), referencia.Token, StringComparison.Ordinal))
                                throw new ProyeccionPreciosException(MensajeToken);
                            tokenVerificado = true;
                        }

                        if (!ConversionPrecios.SeReconstruye(pesosActual, referencia.Compra!.Value))
                            throw new ProyeccionPreciosException(
                                "Con la cotización aplicada ese importe no puede guardarse en dólares sin perder centavos.");

                        EscribirPar(entry, pesos, pesosActual, usd, ConversionPrecios.AUsd(pesosActual, referencia.Compra.Value));
                    }
                    else if (usdEnviado && usdActual != usdBase)
                    {
                        // Entidad desconectada que no trae la referencia: se conserva la guardada.
                        Asignar(usd, usdBase);
                    }
                }

                if (derivoDesdeUsd && entry.Entity is ProductoPrecioLista)
                {
                    var margen = entry.Property(nameof(ProductoPrecioLista.MargenValor));
                    Asignar(margen,
                        Efectivo(entry, persistido, nameof(ProductoPrecioLista.Precio))
                        - Efectivo(entry, persistido, nameof(ProductoPrecioLista.Costo)));
                    if (!nuevo)
                        margen.IsModified = true;
                }
            }
        }

        private static void VerificarModoPesos(List<EntityEntry> precios, Func<string?> tokenDeclarado)
        {
            var cambiaPesos = false;
            foreach (var entry in precios)
            {
                foreach (var par in Pares[entry.Metadata.ClrType])
                {
                    var usd = entry.Property(par.Usd);
                    if (usd.CurrentValue != null && (entry.State == EntityState.Added || usd.IsModified))
                        throw new ProyeccionPreciosException(
                            "No se pueden guardar referencias en dólares en modo pesos. " + MensajeToken);

                    var pesos = entry.Property(par.Pesos);
                    cambiaPesos |= entry.State == EntityState.Added || pesos.IsModified;
                }
            }

            // Un formulario abierto en modo dolarizado y enviado después de la reversión trae importes de otra cotización.
            if (cambiaPesos && !string.IsNullOrEmpty(tokenDeclarado()))
                throw new ProyeccionPreciosException(MensajeToken);
        }

        private static void MarcarPeriodo(List<EntityEntry> historiales, int epoca)
        {
            foreach (var entry in historiales)
            {
                var propiedad = entry.Property(nameof(PriceChangeBatch.EpocaMonetaria));
                propiedad.CurrentValue ??= epoca;
            }
        }

        private static async Task<Dictionary<(Type, int), object>> LeerPersistidosAsync(
            AppDbContext context, List<EntityEntry> precios, CancellationToken cancellationToken)
        {
            var resultado = new Dictionary<(Type, int), object>();
            var modificados = precios.Where(e => e.State == EntityState.Modified).ToList();

            await LeerAsync(context.Productos);
            await LeerAsync(context.ProductosPrecios);
            await LeerAsync(context.ServiciosVentaPrecios);
            return resultado;

            async Task LeerAsync<T>(DbSet<T> conjunto) where T : AuditableEntity
            {
                var ids = modificados.Where(e => e.Metadata.ClrType == typeof(T)).Select(IdDe).ToList();
                if (ids.Count == 0)
                    return;

                foreach (var fila in await conjunto.AsNoTracking().IgnoreQueryFilters()
                             .Where(e => ids.Contains(e.Id)).ToListAsync(cancellationToken))
                    resultado[(typeof(T), fila.Id)] = fila;
            }
        }

        private static int IdDe(EntityEntry entry) => ((AuditableEntity)entry.Entity).Id;

        private static decimal Valor(object entidad, string propiedad) =>
            (decimal)entidad.GetType().GetProperty(propiedad)!.GetValue(entidad)!;

        private static decimal? ValorOpcional(object entidad, string propiedad) =>
            (decimal?)entidad.GetType().GetProperty(propiedad)!.GetValue(entidad);

        /// <summary>
        /// Escribe las dos columnas del par juntas. Se fuerzan como modificadas: en una entidad adjunta a medias el valor
        /// calculado puede coincidir con el predeterminado del objeto y EF dejaría en la base el valor anterior.
        /// </summary>
        private static void EscribirPar(
            EntityEntry entry, PropertyEntry pesos, decimal valorPesos, PropertyEntry usd, decimal valorUsd)
        {
            Asignar(pesos, valorPesos);
            Asignar(usd, valorUsd);
            if (entry.State != EntityState.Modified)
                return;

            pesos.IsModified = true;
            usd.IsModified = true;
        }

        /// <summary>El valor que va a quedar guardado: el del objeto si se escribe, o el que ya estaba.</summary>
        private static decimal Efectivo(EntityEntry entry, object? persistido, string propiedad) =>
            persistido == null || entry.Property(propiedad).IsModified
                ? (decimal)entry.Property(propiedad).CurrentValue!
                : Valor(persistido, propiedad);

        private static void Asignar(PropertyEntry propiedad, decimal? valor)
        {
            if (!Equals(propiedad.CurrentValue, valor))
                propiedad.CurrentValue = valor;
        }
    }
}
