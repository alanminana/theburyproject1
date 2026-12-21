using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using TheBuryProject.Models.Enums;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Helpers;

/// <summary>
/// Textos y datos de presentación de Configuración → Medios de pago. No calcula importes ni decide reglas: dice en palabras lo que ya
/// está configurado y arma los datos con los que se cargan sus tres diálogos (medio, tarjeta y plan).
/// </summary>
public static class MediosPagoUi
{
    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-AR");

    /// <summary>Con las mayúsculas y la forma que leen el usuario y los scripts: los datos del diálogo en camelCase, los campos tal cual.</summary>
    private static readonly JsonSerializerOptions Opciones = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// Con qué se abre un diálogo: <c>Tipo</c> es «medio», «tarjeta» o «plan», <c>Accion</c> es la URL que guarda, <c>Valores</c> los campos del formulario por su nombre,
    /// <c>Quitar</c> la URL que quita (null si no corresponde) y <c>CuotasYMoras</c> si el medio cobra cuotas de crédito.
    /// </summary>
    public sealed record Dialogo(
        string Tipo,
        string Titulo,
        string? Accion,
        IReadOnlyDictionary<string, string?> Valores,
        string? Quitar = null,
        bool Alta = false,
        bool CuotasYMoras = false,
        string? Error = null);

    /// <summary>Lo escrito en un alta o edición que el servidor rechazó (<c>TempData["MediosBorrador"]</c>).</summary>
    public sealed record Borrador(string Dialogo, string Error, Dictionary<string, string?> Campos)
    {
        /// <summary>Qué se estaba cambiando; null si era un alta.</summary>
        public int? Id => Entero("id");

        internal int? Entero(string campo) =>
            int.TryParse(Campos.GetValueOrDefault(campo), NumberStyles.Integer, CultureInfo.InvariantCulture, out var valor) ? valor : null;
    }

    /// <summary>
    /// Un nombre de la lista con sus renglones: un medio sin tarjetas, una tarjeta o «Todas las tarjetas». <c>TextoAgregar</c> es null si no
    /// admite cuotas.
    /// </summary>
    public sealed record Grupo(
        MedioPagoGlobalAdminViewModel Medio,
        TarjetaGlobalAdminViewModel? Tarjeta,
        string Nombre,
        IReadOnlyList<PlanPagoGlobalAdminViewModel> Planes,
        string? TextoAgregar,
        string SinPlanes,
        IReadOnlyList<string> Notas,
        bool PuedeEditar)
    {
        /// <summary>El nombre es el del medio (Efectivo) y no el de una de sus tarjetas.</summary>
        public bool EsMedio => !LlevaTarjetas(Medio.TipoPago);
    }

    public static IReadOnlyList<Grupo> Grupos(MedioPagoGlobalAdminViewModel medio, bool puedeEditar)
    {
        if (!LlevaPlanes(medio.TipoPago))
            return
            [
                new(medio, null, medio.Nombre, [], null, medio.TipoPago == TipoPago.CreditoPersonal
                    ? "Sus planes, recargos y límites se configuran aparte."
                    : "Quedó de una versión anterior del sistema: no admite tarjetas ni recargos nuevos.", Notas(medio), puedeEditar)
            ];

        var generales = PlanesDe(medio, null, activos: true);
        if (!LlevaTarjetas(medio.TipoPago))
            return
            [
                new(medio, null, medio.Nombre, generales, generales.Count == 0 ? "Agregar recargo o descuento" : "Agregar cuotas",
                    "Sin recargo ni descuento", Notas(medio), puedeEditar)
            ];

        return medio.Tarjetas.Where(t => t.Activa).OrderBy(t => t.Nombre, StringComparer.Create(Es, ignoreCase: true))
            .Select(t => new Grupo(medio, t, t.Nombre, PlanesDe(medio, t.Id, activos: true), "Agregar cuotas",
                "Todavía no tiene cuotas propias.", Escritas(t.Observaciones), puedeEditar))
            .Append(new Grupo(medio, null, "Todas las tarjetas", generales, "Agregar cuotas",
                "No hay cuotas para todas las tarjetas.", ["Se ofrecen con cualquier tarjeta, además de las propias."], puedeEditar))
            .ToList();
    }

    /// <summary>Lo que hay que saber del medio y no se ve en sus renglones.</summary>
    public static IReadOnlyList<string> Notas(MedioPagoGlobalAdminViewModel medio)
    {
        var tipo = Tipo(medio.TipoPago);
        // Sin un renglón de 1 pago que lo muestre, el recargo propio del medio solo se ve acá.
        var recargoPropio = medio.Activo && CobraCuotas(medio.TipoPago) && PlanDeUnPago(medio) is null && AjusteEnCuotas(medio) is var ajuste && ajuste != SinAjuste
            ? $"Al cobrar cuotas y moras de crédito: {ajuste}."
            : null;
        return Escritas(
            string.Equals(medio.Nombre, tipo, StringComparison.OrdinalIgnoreCase) ? null : $"Tipo: {tipo}",
            medio.Descripcion,
            recargoPropio);
    }

    /// <summary>Si el recargo o descuento de este plan alcanza también a las cuotas y moras de crédito. Null si no es el plan que se usa ahí.</summary>
    public static string? NotaEnCuotas(MedioPagoGlobalAdminViewModel medio, PlanPagoGlobalAdminViewModel plan) =>
        !medio.Activo || !CobraCuotas(medio.TipoPago) || plan.AjustePorcentaje == 0m || PlanDeUnPago(medio)?.Id != plan.Id ? null
        : medio.AplicaAjusteEnCobroCuotas ? "También al cobrar cuotas y moras de crédito"
        : "No se aplica al cobrar cuotas y moras de crédito";

    private static string[] Escritas(params string?[] textos) => textos.Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => t!).ToArray();

    public static IReadOnlyList<TarjetaGlobalAdminViewModel> TarjetasQuitadas(MedioPagoGlobalAdminViewModel medio) =>
        LlevaTarjetas(medio.TipoPago) ? medio.Tarjetas.Where(t => !t.Activa).OrderBy(t => t.Nombre).ToList() : [];

    /// <summary>Los planes quitados que se pueden volver a usar: los de una tarjeta quitada vuelven con ella.</summary>
    public static IReadOnlyList<PlanPagoGlobalAdminViewModel> PlanesQuitados(MedioPagoGlobalAdminViewModel medio) =>
        !LlevaPlanes(medio.TipoPago) ? [] : medio.Planes
            .Where(p => !p.Activo && (p.ConfiguracionTarjetaId is null || medio.Tarjetas.Any(t => t.Activa && t.Id == p.ConfiguracionTarjetaId)))
            .OrderBy(p => p.NombreTarjeta).ThenBy(p => p.CantidadCuotas).ToList();

    public static Borrador? LeerBorrador(string? json) =>
        string.IsNullOrWhiteSpace(json) ? null : JsonSerializer.Deserialize<Borrador>(json, Opciones);

    // ── Con qué se abre cada diálogo (atributo data-medios-datos) ──

    public static string MedioNuevo(IUrlHelper url) => Json(DialogoMedio(url, null));

    public static string CambiarMedio(IUrlHelper url, MedioPagoGlobalAdminViewModel medio) => Json(DialogoMedio(url, medio));

    public static string TarjetaNueva(IUrlHelper url, MedioPagoGlobalAdminViewModel medio) => Json(DialogoTarjeta(url, medio, null));

    public static string CambiarTarjeta(IUrlHelper url, MedioPagoGlobalAdminViewModel medio, TarjetaGlobalAdminViewModel tarjeta) =>
        Json(DialogoTarjeta(url, medio, tarjeta));

    public static string PlanNuevo(IUrlHelper url, MedioPagoGlobalAdminViewModel medio, int? tarjetaId) =>
        Json(DialogoPlan(url, medio, null, tarjetaId));

    public static string CambiarPlan(IUrlHelper url, MedioPagoGlobalAdminViewModel medio, PlanPagoGlobalAdminViewModel plan) =>
        Json(DialogoPlan(url, medio, plan, plan.ConfiguracionTarjetaId));

    /// <summary>El diálogo rechazado, con lo escrito y el motivo. Null si lo que se cambiaba ya no está en la pantalla.</summary>
    public static Dialogo? Reabrir(IUrlHelper url, MedioPagoGlobalAdminViewModel? medio, Borrador borrador)
    {
        var plan = medio?.Planes.FirstOrDefault(p => p.Id == borrador.Id);
        var tarjeta = medio?.Tarjetas.FirstOrDefault(t => t.Id == borrador.Id);
        var dialogo = borrador.Dialogo switch
        {
            "medio" when borrador.Id is null || medio?.Id == borrador.Id => DialogoMedio(url, borrador.Id is null ? null : medio),
            "tarjeta" when medio != null && (borrador.Id is null || tarjeta != null) => DialogoTarjeta(url, medio, tarjeta),
            "plan" when medio != null && (borrador.Id is null || plan != null) =>
                DialogoPlan(url, medio, plan, borrador.Entero(nameof(PlanPagoGlobalCommandViewModel.ConfiguracionTarjetaId))),
            _ => null
        };
        return dialogo is null ? null : dialogo with { Valores = borrador.Campos, Error = borrador.Error };
    }

    public static string Json(Dialogo dialogo) => JsonSerializer.Serialize(dialogo, Opciones);

    private static Dialogo DialogoMedio(IUrlHelper url, MedioPagoGlobalAdminViewModel? medio) => medio is null
        ? new("medio", "Agregar medio de pago", Ruta(url, "CrearMedioPagoGlobal"),
            new Dictionary<string, string?> { [nameof(MedioPagoGlobalCommandViewModel.Activo)] = Logico(true) }, Alta: true)
        : new("medio", $"Editar {medio.Nombre}", Ruta(url, "EditarMedioPagoGlobal", medio.Id), Valores(medio),
            Ruta(url, "EliminarMedioPagoGlobal", medio.Id), CuotasYMoras: CobraCuotas(medio.TipoPago));

    private static Dialogo DialogoTarjeta(IUrlHelper url, MedioPagoGlobalAdminViewModel medio, TarjetaGlobalAdminViewModel? tarjeta) => tarjeta is null
        ? new("tarjeta", "Agregar tarjeta", Ruta(url, "CrearTarjetaGlobal"), Valores(medio, null), Alta: true)
        : new("tarjeta", $"Editar {tarjeta.Nombre}", Ruta(url, "EditarTarjetaGlobal", tarjeta.Id), Valores(medio, tarjeta),
            tarjeta.Activa ? Ruta(url, "CambiarEstadoTarjetaGlobal", tarjeta.Id, medio.Id) : null);

    private static Dialogo DialogoPlan(IUrlHelper url, MedioPagoGlobalAdminViewModel medio, PlanPagoGlobalAdminViewModel? plan, int? tarjetaId) => plan is null
        ? new("plan", LlevaTarjetas(medio.TipoPago) ? $"Agregar cuotas {Alcance(medio, tarjetaId)}" : $"Agregar recargo o descuento {Alcance(medio, null)}",
            Ruta(url, "CrearPlanGlobal"), ValoresPlanNuevo(medio, tarjetaId), Alta: true)
        : new("plan", $"Editar {NombrePlan(medio, plan)}", Ruta(url, "EditarPlanGlobal", plan.Id), Valores(plan),
            plan.Activo ? Ruta(url, "CambiarEstadoPlanGlobal", plan.Id, medio.Id) : null);

    private static string? Ruta(IUrlHelper url, string accion, int? id = null, int? medioId = null) =>
        url.Action(accion, "ConfiguracionPago", new { id, medioId });

    public static string Tipo(TipoPago tipo) => tipo switch
    {
        TipoPago.Efectivo => "Efectivo",
        TipoPago.Transferencia => "Transferencia",
        TipoPago.TarjetaDebito => "Tarjeta de débito",
        TipoPago.TarjetaCredito => "Tarjeta de crédito",
        TipoPago.Cheque => "Cheque",
        TipoPago.CreditoPersonal => "Crédito personal",
        TipoPago.MercadoPago => "Mercado Pago",
        TipoPago.CuentaCorriente => "Cuenta corriente",
        TipoPago.Tarjeta => "Tarjeta (versión anterior)",
        _ => tipo.ToString()
    };

    public static string Icono(TipoPago tipo) => tipo switch
    {
        TipoPago.Efectivo => "payments",
        TipoPago.Transferencia => "account_balance",
        TipoPago.TarjetaDebito or TipoPago.TarjetaCredito or TipoPago.Tarjeta => "credit_card",
        TipoPago.Cheque => "receipt_long",
        TipoPago.CreditoPersonal => "credit_score",
        TipoPago.MercadoPago => "qr_code_2",
        TipoPago.CuentaCorriente => "account_balance_wallet",
        _ => "tune"
    };

    public static bool LlevaTarjetas(TipoPago tipo) => tipo is TipoPago.TarjetaCredito or TipoPago.TarjetaDebito;

    public static bool LlevaPlanes(TipoPago tipo) => tipo is not (TipoPago.CreditoPersonal or TipoPago.Tarjeta);

    /// <summary>Medios con los que se cobran cuotas y moras de crédito (los de <c>MediosPagoCredito</c>; no se aceptan cheques).</summary>
    public static bool CobraCuotas(TipoPago tipo) =>
        tipo is TipoPago.Efectivo or TipoPago.Transferencia or TipoPago.TarjetaDebito or TipoPago.TarjetaCredito;

    public static string Cuotas(int cantidad) => cantidad == 1 ? "1 pago" : $"{cantidad} cuotas";

    /// <summary>«Recargo 10 %», «Descuento 5 %» o «Sin recargo»: el sentido va en la palabra, nunca en el signo.</summary>
    public static string Ajuste(decimal porcentaje) => porcentaje switch
    {
        > 0m => $"Recargo {Numero(porcentaje)}",
        < 0m => $"Descuento {Numero(-porcentaje)}",
        _ => "Sin recargo"
    };

    private static string Numero(decimal porcentaje) => porcentaje.ToString("0.####", Es) + " %";

    /// <summary>«3 cuotas de Visa», «1 pago para todas las tarjetas» o «1 pago con Efectivo».</summary>
    public static string NombrePlan(MedioPagoGlobalAdminViewModel medio, PlanPagoGlobalAdminViewModel plan) =>
        $"{Cuotas(plan.CantidadCuotas)} {Alcance(medio, plan.ConfiguracionTarjetaId)}";

    private static string Alcance(MedioPagoGlobalAdminViewModel medio, int? tarjetaId) =>
        tarjetaId is null
            ? LlevaTarjetas(medio.TipoPago) ? "para todas las tarjetas" : $"con {medio.Nombre}"
            : $"de {medio.Tarjetas.FirstOrDefault(t => t.Id == tarjetaId)?.Nombre ?? "la tarjeta"}";

    public static string Cantidad(int cantidad, string singular, string? plural = null) =>
        $"{cantidad} {(cantidad == 1 ? singular : plural ?? singular + "s")}";

    private const string SinAjuste = "sin recargo ni descuento";

    /// <summary>Lo que se aplica al cobrar cuotas y moras: el plan de 1 pago sin tarjeta y, si no hay, el recargo propio del medio.</summary>
    public static string AjusteEnCuotas(MedioPagoGlobalAdminViewModel medio)
    {
        if (!medio.AplicaAjusteEnCobroCuotas)
            return SinAjuste;
        var porcentaje = PlanDeUnPago(medio)?.AjustePorcentaje ?? (medio.TieneRecargo ? medio.PorcentajeRecargo : null) ?? 0m;
        return porcentaje == 0m ? SinAjuste : Ajuste(porcentaje).ToLower(Es);
    }

    private static PlanPagoGlobalAdminViewModel? PlanDeUnPago(MedioPagoGlobalAdminViewModel medio) =>
        PlanesDe(medio, null, activos: true).FirstOrDefault(p => p.CantidadCuotas == 1);

    /// <summary>En el orden en que se ofrecen al vender.</summary>
    public static IReadOnlyList<PlanPagoGlobalAdminViewModel> PlanesDe(MedioPagoGlobalAdminViewModel medio, int? tarjetaId, bool activos) =>
        medio.Planes.Where(p => p.ConfiguracionTarjetaId == tarjetaId && p.Activo == activos)
            .OrderBy(p => p.Orden).ThenBy(p => p.CantidadCuotas).ToList();

    // ── Campos de cada formulario, por su nombre ──

    public static Dictionary<string, string?> Valores(MedioPagoGlobalAdminViewModel medio) => new()
    {
        [nameof(MedioPagoGlobalEditViewModel.Nombre)] = medio.Nombre,
        [nameof(MedioPagoGlobalEditViewModel.Descripcion)] = medio.Descripcion,
        [nameof(MedioPagoGlobalEditViewModel.Activo)] = Logico(medio.Activo),
        [nameof(MedioPagoGlobalEditViewModel.AplicaAjusteEnCobroCuotas)] = Logico(medio.AplicaAjusteEnCobroCuotas)
    };

    /// <summary>El tipo de tarjeta sale del medio: el servidor no admite otro.</summary>
    public static Dictionary<string, string?> Valores(MedioPagoGlobalAdminViewModel medio, TarjetaGlobalAdminViewModel? tarjeta) => new()
    {
        [nameof(TarjetaGlobalCommandViewModel.ConfiguracionPagoId)] = Entero(medio.Id),
        [nameof(TarjetaGlobalCommandViewModel.TipoTarjeta)] =
            (medio.TipoPago == TipoPago.TarjetaDebito ? TipoTarjeta.Debito : TipoTarjeta.Credito).ToString(),
        [nameof(TarjetaGlobalCommandViewModel.NombreTarjeta)] = tarjeta?.Nombre,
        [nameof(TarjetaGlobalCommandViewModel.Activa)] = Logico(tarjeta?.Activa ?? true),
        [nameof(TarjetaGlobalCommandViewModel.Observaciones)] = tarjeta?.Observaciones
    };

    public static Dictionary<string, string?> Valores(PlanPagoGlobalAdminViewModel plan) => new()
    {
        [nameof(PlanPagoGlobalCommandViewModel.ConfiguracionPagoId)] = Entero(plan.ConfiguracionPagoId),
        [nameof(PlanPagoGlobalCommandViewModel.ConfiguracionTarjetaId)] = plan.ConfiguracionTarjetaId is { } id ? Entero(id) : null,
        [nameof(PlanPagoGlobalCommandViewModel.TipoAjuste)] = plan.TipoAjuste.ToString(),
        [nameof(PlanPagoGlobalCommandViewModel.CantidadCuotas)] = Entero(plan.CantidadCuotas),
        [nameof(PlanPagoGlobalCommandViewModel.AjustePorcentaje)] = plan.AjustePorcentaje.ToString("0.####", CultureInfo.InvariantCulture),
        [nameof(PlanPagoGlobalCommandViewModel.Activo)] = Logico(plan.Activo),
        [nameof(PlanPagoGlobalCommandViewModel.Etiqueta)] = plan.Etiqueta,
        [nameof(PlanPagoGlobalCommandViewModel.Orden)] = Entero(plan.Orden),
        [nameof(PlanPagoGlobalCommandViewModel.Observaciones)] = plan.Observaciones
    };

    /// <summary>Un plan nuevo. Con un orden ya cargado va al final de la lista; si nadie lo usó, ordenan las cuotas.</summary>
    public static Dictionary<string, string?> ValoresPlanNuevo(MedioPagoGlobalAdminViewModel medio, int? tarjetaId)
    {
        var planes = PlanesDe(medio, tarjetaId, activos: true);
        var ultimo = planes.Count == 0 ? 0 : planes.Max(p => p.Orden);
        var valores = Valores(new PlanPagoGlobalAdminViewModel
        {
            ConfiguracionPagoId = medio.Id,
            ConfiguracionTarjetaId = tarjetaId,
            CantidadCuotas = 1,
            Activo = true,
            TipoAjuste = TipoAjustePagoPlan.Porcentaje,
            Orden = ultimo == 0 ? 0 : ultimo + 1
        });
        if (planes.Any(p => p.CantidadCuotas == 1))
            valores[nameof(PlanPagoGlobalCommandViewModel.CantidadCuotas)] = null; // el de 1 pago ya está: se elige otro
        return valores;
    }

    private static string Logico(bool valor) => valor ? "true" : "false";

    private static string Entero(int valor) => valor.ToString(CultureInfo.InvariantCulture);
}
