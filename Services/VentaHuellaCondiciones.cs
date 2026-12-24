using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Services.Moneda;

namespace TheBuryProject.Services;

/// <summary>
/// Fase 4.9 (circuito de permisos): huella de las condiciones comerciales y financieras de una venta y su crédito. Representa lo que se
/// aprobó o se revisó (cliente, medio de pago, líneas, importes, moneda y pacto, condiciones del crédito y del plan en dólares), no los
/// movimientos operativos (estado, caja, auditoría, fechas de configuración). Serialización canónica versionada, decimales invariantes y
/// líneas en orden estable.
/// <list type="bullet">
/// <item>C-15: se registra al configurar un crédito en dólares; si al confirmar no coincide, la autorización quedó invalidada.</item>
/// <item>Pantalla de confirmación: la venta que revisó el cajero tiene que ser la que se confirma (se verifica dentro de la transacción).</item>
/// </list>
/// </summary>
public static class VentaHuellaCondiciones
{
    public const string Version = "v1";

    private static string? DocumentoContactoLibre(Venta venta) =>
        venta.DniClienteLibre is null || VentaContactoLibre.NormalizarTipo(venta.TipoDocumentoClienteLibre) is not { } tipo
            ? venta.DniClienteLibre
            : tipo + ":" + venta.DniClienteLibre;

    public static string Calcular(Venta venta, Credito? credito, CondicionesPlanDolares? planDolares)
    {
        ArgumentNullException.ThrowIfNull(venta);
        var sb = new StringBuilder(512);
        void Campo(string nombre, object? valor) => sb.Append(nombre).Append('=').Append(Formatear(valor)).Append(';');

        sb.Append(Version).Append('|');
        Campo("venta", venta.Id);
        Campo("cliente", venta.ClienteId);
        // El tipo de documento se suma al mismo campo solo cuando no es DNI: las huellas de las ventas anteriores (sin tipo)
        // y las de un DNI dan exactamente lo mismo que antes, y una autorización en curso no se invalida.
        Campo("clienteLibreDni", venta.ClienteId is null ? DocumentoContactoLibre(venta) : null);
        Campo("clienteLibreNombre", venta.ClienteId is null ? venta.NombreClienteLibre : null);
        Campo("tipoPago", (int)venta.TipoPago);
        Campo("subtotal", venta.Subtotal);
        Campo("descuento", venta.Descuento);
        Campo("iva", venta.IVA);
        Campo("total", venta.Total);
        Campo("ajusteMedio", venta.AjusteMedioPagoMonto);
        Campo("envio", venta.Envio?.CostoEnvio);
        Campo("envioIncluido", venta.Envio?.IncluidoEnTotal);
        Campo("moneda", (int)venta.MonedaComercial);
        Campo("totalUsd", venta.TotalPactadoUsd);
        Campo("pactoId", venta.CotizacionPactadaId);
        Campo("pacto", venta.CotizacionPactada);
        Campo("credito", venta.CreditoId);
        Campo("notaCredito", venta.NotaCreditoId);

        var lineas = (venta.Detalles ?? [])
            .Where(d => !d.IsDeleted)
            .OrderBy(d => d.ProductoId).ThenBy(d => d.Cantidad).ThenBy(d => d.PrecioUnitario).ThenBy(d => d.Subtotal);
        foreach (var d in lineas)
        {
            sb.Append("L[");
            Campo("p", d.ProductoId);
            Campo("c", d.Cantidad);
            Campo("pu", d.PrecioUnitario);
            Campo("d", d.Descuento);
            Campo("dg", d.DescuentoGeneralProrrateado);
            Campo("s", d.Subtotal);
            Campo("sf", d.SubtotalFinal);
            Campo("usd", d.PrecioUnitarioUsd);
            Campo("tp", d.TipoPago is { } tp ? (int)tp : null);
            Campo("plan", d.ProductoCondicionPagoPlanId);
            sb.Append(']');
        }

        if (credito is not null)
        {
            sb.Append("|C|");
            Campo("id", credito.Id);
            Campo("cliente", credito.ClienteId);
            Campo("modalidad", (int)credito.Modalidad);
            Campo("cuotas", credito.CantidadCuotas);
            Campo("tasa", credito.TasaInteres);
            Campo("tasaAplicada", credito.TasaInteresAplicada);
            Campo("aprobado", credito.MontoAprobado);
            Campo("gastos", credito.GastosAdministrativos);
            Campo("gastosUsd", credito.GastosAdministrativosUsd);
            Campo("financiadoUsd", credito.MontoFinanciadoUsd);
            Campo("tcId", credito.TipoCambioOrigenId);
            Campo("tc", credito.TipoCambioOrigen);
            Campo("anticipoUsd", credito.AnticipoPactoUsd);
            Campo("anticipoBillete", credito.AnticipoBilletePactoUsd);
            Campo("pactoVenta", credito.CotizacionPactoVentaId);
            Campo("primeraCuota", credito.FechaPrimeraCuota?.Date);
            Campo("metodo", credito.MetodoCalculoAplicado is { } m ? (int)m : null);
            Campo("cobrarPrimera", credito.CobrarPrimeraCuotaSolicitada);
            Campo("medioPrimera", credito.MedioPagoPrimeraCuota);
            Campo("garante", credito.GaranteId);
            Campo("requiereGarante", credito.RequiereGarante);
        }

        if (planDolares is not null)
        {
            sb.Append("|P|");
            Campo("plan", planDolares.PlanId);
            Campo("cuotas", planDolares.CantidadCuotas);
            Campo("tasaUsd", planDolares.TasaMensualUsd);
            Campo("gastos", planDolares.GastosAdministrativosPesos);
            Campo("financiar", planDolares.FinanciarGastos);
        }

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString()));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static string Formatear(object? valor) => valor switch
    {
        null => "~",
        decimal d => d.ToString("0.############################", CultureInfo.InvariantCulture),
        DateTime f => f.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        bool b => b ? "1" : "0",
        string s => s.Replace("\\", "\\\\").Replace(";", "\\;").Replace("=", "\\="),
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ => valor.ToString() ?? "~"
    };
}

/// <summary>
/// Fase 4.9: huella de la venta que revisó quien confirma desde la pantalla de confirmación (por solicitud). VentaService la verifica
/// dentro de la transacción, con la venta y el crédito ya bloqueados: si no coincide, no se confirma nada.
/// </summary>
public sealed class ConfirmacionEsperada
{
    public string? HuellaVenta { get; set; }

    public const string MensajeVentaCambio =
        "La venta cambió mientras la revisabas (líneas, importes, cliente o crédito). No se confirmó nada: revisala de nuevo.";
}
