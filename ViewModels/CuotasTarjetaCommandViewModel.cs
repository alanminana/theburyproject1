using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.ViewModels;

/// <summary>Qué se cobra en unas cuotas. El sentido va en la palabra: el signo del porcentaje lo pone el servidor.</summary>
public enum SentidoAjusteCuota
{
    Ninguno = 0,
    Recargo = 1,
    Descuento = 2
}

/// <summary>
/// Configuración → Medios de pago (D7): todas las cuotas de una tarjeta, de «Todas las tarjetas» o de un medio sin tarjetas, en una
/// sola ventana con un solo «Guardar». De cada plan viaja solo lo que se cambia ahí (qué se cobra y el porcentaje, sin signo); el resto
/// sale de la fila guardada (<c>ConfiguracionPagoService.ActualizarCuotasTarjetaAsync</c>).
/// </summary>
public sealed class CuotasTarjetaCommandViewModel
{
    [Required]
    public int ConfiguracionPagoId { get; set; }

    /// <summary>Null: las cuotas para todas las tarjetas o las de un medio sin tarjetas.</summary>
    public int? ConfiguracionTarjetaId { get; set; }

    public List<CuotaTarjetaFilaViewModel> Filas { get; set; } = [];
}

public sealed class CuotaTarjetaFilaViewModel
{
    public int PlanId { get; set; }

    /// <summary>Null si no llegó: no se toma como «Nada», que dejaría el plan sin recargo.</summary>
    public SentidoAjusteCuota? Sentido { get; set; }

    /// <summary>Sin signo. Con «Nada» no viaja.</summary>
    [ModelBinder(typeof(DecimalModelBinder))]
    public decimal? Porcentaje { get; set; }
}

/// <summary>
/// Cómo terminó la ventana de cuotas. <see cref="Alcance"/> completa el mensaje («de Visa», «para todas las tarjetas», «de Efectivo»);
/// si se rechazó, <see cref="Error"/> dice por qué y <see cref="PlanIdConError"/>, en qué cuota (null si no es de una sola).
/// </summary>
public sealed record CuotasTarjetaResultado(string Alcance, int Cambiadas, string? Error = null, int? PlanIdConError = null)
{
    public bool Ok => Error is null;
}

/// <summary>Lo que se había escrito en una cuota cuando el servidor rechazó la ventana, tal como llegó.</summary>
public sealed record CuotaEscrita(string? Sentido, string? Porcentaje);

/// <summary>
/// La ventana de un renglón que el servidor rechazó: el <see cref="Motivo"/> que se ve arriba y, en <see cref="Datos"/>, lo que lee
/// configuracion-pagos.js para volver a escribirla (JSON: <c>error</c>, el plan que hay que corregir, y <c>escrito</c>, lo de cada plan).
/// </summary>
public sealed record CuotasRechazadas(string Motivo, string Datos);

public static class CuotasTarjetaUi
{
    /// <summary>Campo del borrador (<c>TempData["MediosBorrador"]</c>) con el plan que hay que corregir.</summary>
    public const string PlanConError = "PlanConError";

    /// <summary>De quién son las cuotas: «de Visa», «para todas las tarjetas» o «de Efectivo». Lo usan el botón, el título y el aviso.</summary>
    public static string Alcance(TipoPago tipoMedio, string nombreMedio, string? nombreTarjeta) =>
        nombreTarjeta is not null ? $"de {nombreTarjeta}"
            : MediosPagoUi.LlevaTarjetas(tipoMedio) ? "para todas las tarjetas"
            : $"de {nombreMedio}";

    public static string Alcance(MediosPagoUi.Grupo grupo) => Alcance(grupo.Medio.TipoPago, grupo.Medio.Nombre, grupo.Tarjeta?.Nombre);

    /// <summary>El motivo del rechazo con la cuota adelante («3 cuotas: …»), si el servidor no la nombró.</summary>
    public static string Motivo(string error, int? cantidadCuotas)
    {
        if (cantidadCuotas is not int cantidad || error.Length == 0)
            return error;
        var cuotas = MediosPagoUi.Cuotas(cantidad);
        return error.StartsWith(cuotas + ":", StringComparison.Ordinal)
            ? error
            : $"{cuotas}: {char.ToLower(error[0], CultureInfo.GetCultureInfo("es-AR"))}{error[1..]}";
    }

    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    /// <summary>El rechazo, si es de este renglón (el mismo medio y la misma tarjeta, o los dos sin tarjeta); si no, null.</summary>
    public static CuotasRechazadas? Rechazo(MediosPagoUi.Borrador? borrador, MediosPagoUi.Grupo grupo)
    {
        if (borrador is not { Dialogo: "cuotas" }
            || borrador.Entero(nameof(CuotasTarjetaCommandViewModel.ConfiguracionPagoId)) != grupo.Medio.Id
            || borrador.Entero(nameof(CuotasTarjetaCommandViewModel.ConfiguracionTarjetaId)) != grupo.Tarjeta?.Id)
            return null;
        var planConError = borrador.Entero(PlanConError);
        var motivo = Motivo(borrador.Error, grupo.Planes.FirstOrDefault(p => p.Id == planConError)?.CantidadCuotas);
        return new CuotasRechazadas(motivo, JsonSerializer.Serialize(new { error = planConError, escrito = Escrito(borrador.Campos) }, Web));
    }

    /// <summary>
    /// Lo escrito en cada cuota, por plan, a partir de los campos del formulario rechazado («Filas[0].PlanId», «Filas[0].Sentido»…).
    /// Por plan y no por posición: si mientras tanto cambió la lista, cada valor vuelve a su cuota.
    /// </summary>
    public static IReadOnlyDictionary<int, CuotaEscrita> Escrito(IReadOnlyDictionary<string, string?> campos)
    {
        var escrito = new Dictionary<int, CuotaEscrita>();
        for (var i = 0; campos.TryGetValue($"Filas[{i}].PlanId", out var plan); i++)
        {
            if (int.TryParse(plan, NumberStyles.Integer, CultureInfo.InvariantCulture, out var planId))
                escrito[planId] = new CuotaEscrita(campos.GetValueOrDefault($"Filas[{i}].Sentido"), campos.GetValueOrDefault($"Filas[{i}].Porcentaje"));
        }
        return escrito;
    }
}
