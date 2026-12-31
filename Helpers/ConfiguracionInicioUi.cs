using System.Security.Claims;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Helpers;

/// <summary>
/// Arma la página de inicio de Configuración: qué partes del resumen pedir según lo que el usuario puede ver, y cómo contarlo.
/// Solo presentación: los chequeos son los de <see cref="IConfiguracionResumenService"/>; los permisos, los que ya exige cada
/// pantalla de destino («Configurar» solo con el de escritura).
/// </summary>
public static class ConfiguracionInicioUi
{
    public static ResumenConfiguracionPedido Pedido(ClaimsPrincipal user)
    {
        var visibles = Visibles(user);
        return new ResumenConfiguracionPedido(
            CreditoPersonal: visibles.Contains(NavegacionConfiguracion.Credito),
            Dolar: visibles.Contains(NavegacionConfiguracion.DolarHoy),
            Servicios: visibles.Contains(NavegacionConfiguracion.Servicios),
            // Solo los maestros que la pantalla le muestra: el número coincide con el de Calidad de datos.
            CalidadDatos: visibles.Contains(NavegacionConfiguracion.CalidadDatos) ? CalidadDatosUi.Visibles(user) : []);
    }

    public static ConfiguracionInicioViewModel Armar(ClaimsPrincipal user, ResumenConfiguracion resumen)
    {
        var faltantes = new List<FaltanteConfiguracion>();
        var credito = new DestinoNav("ConfiguracionPago", "CreditoPersonal");
        var actualiza = user.TienePermiso("configuracion", "update");

        if (resumen.FaltaRecargoGeneral is true)
            faltantes.Add(new("Falta el recargo general del crédito personal: sin él no se puede vender en cuotas con crédito personal (puede ser 0 %).",
                credito, "recargo-general", actualiza));
        if (resumen.FaltaPlantillaContrato is true)
            faltantes.Add(new("No hay una plantilla del contrato activa: sin ella no se puede generar el contrato de una venta a crédito.",
                new("ConfiguracionContratoCredito"), null, actualiza));
        if (resumen.FaltaRecargoAtraso is true)
            faltantes.Add(new("No hay un recargo por atraso vigente: el contrato no puede indicar el interés por mora (puede ser 0 %).",
                credito, "s7", user.TienePermiso("configuracion", "managepunitorio")));

        // El dólar en uso va junto a «Dólar de hoy», con el mismo estado que muestra esa pantalla.
        DolarHoyUi? dolar = null;
        string? valorDolar = null;
        if (resumen.Dolar is { } estado)
        {
            dolar = DolarHoyUi.Resolver(estado);
            valorDolar = estado.Efectiva.Cotizacion is { } enUso ? DolarHoyUi.Pesos(enUso.Compra) : null;
            if (dolar.Situacion is SituacionDolar.SinCotizacion)
                faltantes.Add(new("El sistema todavía no tiene un valor del dólar: no se pueden mostrar ni cobrar importes en dólares.",
                    new("ConfiguracionMoneda", "Index", "hoy"), null, user.TienePermiso("moneda", "updaterate")));
        }

        var grupos = NavegacionConfiguracion.Mapa(user)
            .Select(g => new GrupoInicio(g.Clave, g.Titulo, g.Icono, g.Secciones
                .Select(s => s.Clave == NavegacionConfiguracion.DolarHoy && dolar is not null
                    ? new SeccionInicio(s.Titulo, s.Destino, valorDolar, dolar.Insignia, dolar.ClaseInsignia)
                    : new SeccionInicio(s.Titulo, s.Destino, Nota(s.Clave, resumen)))
                .ToList()))
            .ToList();

        return new ConfiguracionInicioViewModel(faltantes, grupos);
    }

    private static string? Nota(string seccion, ResumenConfiguracion resumen) => seccion switch
    {
        NavegacionConfiguracion.Servicios when resumen.ServiciosSinPrecio > 0 =>
            TextoUi.Cantidad(resumen.ServiciosSinPrecio.Value, "se ofrece sin precio", "se ofrecen sin precio"),
        NavegacionConfiguracion.CalidadDatos when resumen.CalidadDatosPendientes > 0 =>
            TextoUi.Cantidad(resumen.CalidadDatosPendientes.Value, "dato por revisar", "datos por revisar"),
        _ => null
    };

    private static HashSet<string> Visibles(ClaimsPrincipal user) =>
        NavegacionConfiguracion.Mapa(user).SelectMany(g => g.Secciones).Select(s => s.Clave).ToHashSet();
}
