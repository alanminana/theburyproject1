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
    /// Datos SINTÉTICOS para las capturas del centro de ayuda (<c>e2e-ayuda/</c>, <c>npm run ayuda:capturas</c>): una cotización oficial y una blue
    /// automáticas y una consulta retenida por variación, para que la pantalla Moneda y cotizaciones y el encabezado muestren sus estados. Inserta
    /// filas directamente, marcadas con <see cref="Marca"/> en <c>CreatedBy</c> / <c>Usuario</c>, y las reemplaza en cada corrida.
    /// Solo corre sobre una base de previsualización (<c>*_Preview</c>) o la base efímera del CI, en un servidor local.
    /// </summary>
    public static class AyudaCapturasE2ESeeder
    {
        public const string Marca = "ayuda-capturas";
        public const decimal OficialCompra = 1245m;
        public const decimal OficialVenta = 1295m;
        public const decimal BlueCompra = 1310m;
        public const decimal RetenidaCompra = 1520m;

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
        }

        public static async Task LimpiarAsync(AppDbContext db)
        {
            db.CotizacionesDolar.RemoveRange(await db.CotizacionesDolar.Where(c => c.CreatedBy == Marca).ToListAsync());
            db.IntentosActualizacionDolar.RemoveRange(await db.IntentosActualizacionDolar.Where(i => i.Usuario == Marca).ToListAsync());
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
