using System.Text.Json;
using TheBuryProject.Filters;
using TheBuryProject.Helpers;
using TheBuryProject.Tests.Helpers;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// Textos de la pestaña «Auditoría» (2026-12-31): la auditoría mostraba los códigos guardados («LoginFallido», «correct»,
/// «calidaddatos», «Usuario:&lt;id&gt;») y «Sistema» como autor de los intentos de entrada. Ahora se leen como en el menú del ERP.
/// </summary>
public class RotulosAuditoriaTests
{
    [Theory]
    [InlineData("LoginFallido", "Contraseña incorrecta")]
    [InlineData("Logout", "Salir del sistema")]
    [InlineData("Login", "Entrar al sistema")]
    [InlineData("correct", "Corregir datos")]
    [InlineData("fijar-precio", "Fijar precio")]
    [InlineData("Crear", "Crear")]
    [InlineData("VerificarDocumento", "Verificar documento")]
    [InlineData("AnularPunitorioCuota", "Anular punitorio cuota")]
    public void Accion_TraduceLosCodigosGuardados(string codigo, string esperado)
        => Assert.Equal(esperado, RotulosAuditoria.Accion(codigo));

    /// <summary>B-6 (R10): los eventos de los cambios de configuración con el valor de antes y el de después.</summary>
    [Theory]
    [InlineData("TarjetaPagoGlobal", "Tarjeta")]
    [InlineData("RecargoGeneralCreditoPersonal", "Recargo general y gastos")]
    [InlineData("PerfilCreditoPersonal", "Perfil de crédito personal")]
    [InlineData("PlanCreditoPersonal", "Plan de crédito personal")]
    [InlineData("CuotasSinRecargoCreditoPersonal", "Cuotas sin recargo")]
    [InlineData("MontosPorPuntajeCredito", "Montos por puntaje")]
    [InlineData("LimitesPorPuntajeCredito", "Límites de crédito por puntaje")]
    [InlineData("SemaforoFinanciero", "Colores de la cuota al simular")]
    [InlineData("UmbralesPuntajeCredito", "Umbrales de puntaje")]
    [InlineData("PreciosServiciosVenta", "Precios de servicios")]
    [InlineData("MargenesRentabilidad", "Márgenes de rentabilidad")]
    [InlineData("PrefijosNumeracion", "Prefijos de numeración")]
    [InlineData("AvisoDatosCliente", "Aviso de datos desactualizados")]
    [InlineData("ConfiguracionMora", "Configuración de mora")]
    public void Accion_LosCambiosDeConfiguracionTienenNombre(string codigo, string esperado)
        => Assert.Equal(esperado, RotulosAuditoria.Accion(codigo));

    [Theory]
    [InlineData("ConfiguracionTarjeta:7", "Tarjeta 7")]
    [InlineData("PerfilCredito:3", "Perfil de crédito 3")]
    [InlineData("ConfiguracionCreditoPersonalCuota", "Plan de crédito personal")]
    [InlineData("ConfiguracionMora:1", "Configuración de mora 1")]
    [InlineData("ConfiguracionRentabilidad", "Configuración de rentabilidad")]
    [InlineData("ConfiguracionActualizacionDatosCliente", "Configuración de clientes")]
    [InlineData("Límites por puntaje", "Límites por puntaje")]
    public void Entidad_LosCambiosDeConfiguracionSeLeenEnCastellano(string codigo, string esperado)
        => Assert.Equal(esperado, RotulosAuditoria.Entidad(codigo, new Dictionary<string, string>()));

    [Theory]
    [InlineData("calidaddatos", "Calidad de datos")]
    [InlineData("clientes", "Clientes")]
    [InlineData("Seguridad", "Seguridad")]
    [InlineData("CuentasPorPagar", "Cuentas por pagar")]
    [InlineData("Moneda", "Dólar")]
    public void Modulo_UsaElNombreDelMenu(string codigo, string esperado)
        => Assert.Equal(esperado, RotulosAuditoria.Modulo(codigo));

    [Theory]
    [InlineData("Sistema", "LoginFallido", "Sin sesión")]
    [InlineData("Sistema", "Bloqueo", "Sin sesión")]
    [InlineData("Sistema", "correct", "Automático")]
    [InlineData("cajero1", "Logout", "cajero1")]
    public void Usuario_DistingueElIntentoDeEntradaDelProcesoAutomatico(string nombre, string accion, string esperado)
        => Assert.Equal(esperado, RotulosAuditoria.Usuario(nombre, accion));

    [Fact]
    public void Entidad_MuestraElNombreDeLaCuentaYLosCodigosComoTexto()
    {
        var nombres = new Dictionary<string, string> { ["u-0001"] = "cajero1" };

        Assert.Equal("Usuario «cajero1»", RotulosAuditoria.Entidad("Usuario:u-0001", nombres));
        Assert.Equal("Usuario que no existe", RotulosAuditoria.Entidad("Usuario:desconocido", nombres));
        Assert.Equal("Usuario borrado", RotulosAuditoria.Entidad("Usuario:otro-id", nombres));
        Assert.Equal("Movimiento de caja 12", RotulosAuditoria.Entidad("MovimientoCaja:12", nombres));
        Assert.Equal("Documento", RotulosAuditoria.Entidad("DocumentoGenerado", nombres));
        Assert.Equal("Cliente", RotulosAuditoria.Entidad("Cliente", nombres));
        // Lo que ya es texto no se toca.
        Assert.Equal("Usuario \"ana\"", RotulosAuditoria.Entidad("Usuario \"ana\"", nombres));
        Assert.Equal("Precios y costos", RotulosAuditoria.Entidad("Precios y costos", nombres));
        Assert.Equal("Producto 12", RotulosAuditoria.Entidad("Producto 12", nombres));
    }

    [Theory]
    [InlineData("AsignarLimiteCredito", "Asignar límite crédito")]
    [InlineData("CrearRMA", "Crear RMA")]
    [InlineData("fijar-precio", "Fijar precio")]
    [InlineData("vincular_nc_fiscal", "Vincular nc fiscal")]
    public void Humanizar_ParteLasPalabrasYPoneLosAcentos(string codigo, string esperado)
        => Assert.Equal(esperado, RotulosAuditoria.Humanizar(codigo));

    /// <summary>Cada acción que cambia datos se registra con un nombre en castellano y un módulo del menú.</summary>
    [Fact]
    public void CadaAccionMutante_TieneNombreEnCastellanoYModuloPropio()
    {
        var ruta = Path.Combine(MutantesInventario.RaizDelRepo(), "scripts", "qa", "seguridad", "inventario-acciones-mutantes.json");
        using var json = JsonDocument.Parse(File.ReadAllText(ruta));
        var enIngles = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "ajax", "create", "edit", "delete", "confirmed", "api", "post", "toggle", "bulk", "quick", "upload", "index", "copy",
            "save", "duplicate", "refresh", "reset", "force", "preview", "test", "job", "sync", "listing", "listings", "claim",
        };
        var faltan = new List<string>();

        foreach (var accion in json.RootElement.EnumerateArray())
        {
            var controlador = accion.GetProperty("controller").GetString()!;
            var nombre = accion.GetProperty("accion").GetString()!;
            if (accion.GetProperty("excluidaPorDiseno").GetBoolean() || !RegistroAccionesFilter.SeRegistraAccion(controlador, nombre))
                continue;

            var texto = RotulosAuditoria.AccionDeEndpoint(controlador, nombre);
            if (string.IsNullOrWhiteSpace(texto) || texto.Split(' ').Any(enIngles.Contains))
                faltan.Add($"{controlador}.{nombre} → «{texto}»");
            if (!RotulosAuditoria.TieneNombres(controlador))
                faltan.Add($"{controlador}: sin módulo o entidad en RotulosAuditoria");
        }

        Assert.True(faltan.Count == 0, "Acciones sin nombre en castellano:\n" + string.Join("\n", faltan.Distinct()));
    }
}
