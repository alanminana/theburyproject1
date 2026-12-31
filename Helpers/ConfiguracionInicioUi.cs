using System.Security.Claims;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Helpers;

/// <summary>
/// Arma la página de inicio de Configuración: qué partes del resumen pedir según lo que el usuario puede ver, y cómo contarlo.
/// Solo presentación: los chequeos son los de <see cref="IConfiguracionResumenService"/>; destino y permisos, los de
/// <see cref="DestinosConfiguracion"/> («Configurar» solo con los que exige guardar en la pantalla de destino).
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

        // Destino, ancla y permiso de cada arreglo: el mismo catálogo que usan los rechazos de ventas, crédito y contrato.
        void Agregar(FaltaConfiguracion falta, string texto)
        {
            var destino = DestinosConfiguracion.De(falta);
            faltantes.Add(new(texto, destino.Destino, destino.Fragmento, destino.PuedeArreglar(user)));
        }

        if (resumen.FaltaRecargoGeneral is true)
            Agregar(FaltaConfiguracion.RecargoGeneral,
                "Falta el recargo general del crédito personal: sin él no se puede vender en cuotas con crédito personal (puede ser 0 %).");
        if (resumen.FaltaPlantillaContrato is true)
            Agregar(FaltaConfiguracion.PlantillaContrato,
                "No hay una plantilla del contrato activa: sin ella no se puede generar el contrato de una venta a crédito.");
        if (resumen.FaltaRecargoAtraso is true)
            Agregar(FaltaConfiguracion.RecargoAtraso,
                "No hay un recargo por atraso vigente: el contrato no puede indicar el interés por mora (puede ser 0 %).");

        // El dólar en uso va junto a «Dólar de hoy», con el mismo estado que muestra esa pantalla.
        DolarHoyUi? dolar = null;
        string? valorDolar = null;
        if (resumen.Dolar is { } estado)
        {
            dolar = DolarHoyUi.Resolver(estado);
            valorDolar = estado.Efectiva.Cotizacion is { } enUso ? DolarHoyUi.Pesos(enUso.Compra) : null;
            if (dolar.Situacion is SituacionDolar.SinCotizacion)
                Agregar(FaltaConfiguracion.CotizacionDolar,
                    "El sistema todavía no tiene un valor del dólar: no se pueden mostrar ni cobrar importes en dólares.");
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
