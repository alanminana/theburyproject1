namespace TheBuryProject.Tests.Unit;

/// <summary>
/// Contratos HTML/JS del Layout global y sus parciales críticos.
/// Objetivo: detectar regresiones al modificar _Layout.cshtml, layout.js o shared-ui.js.
/// Creado en UI-4A — auditoría previa al rework visual del Layout (UI-4B/UI-4C).
/// </summary>
public class LayoutUiContractTests
{
    // ── _Layout.cshtml: estructura principal ──────────────────────────────

    [Fact]
    public void Layout_TieneContenedorPrincipalFlex()
    {
        var layout = ReadLayout();
        Assert.Contains("class=\"flex h-screen overflow-hidden\"", layout);
    }

    [Fact]
    public void Layout_TieneSidebarConId()
    {
        var layout = ReadLayout();
        Assert.Contains("id=\"sidebar\"", layout);
        Assert.Contains("<aside id=\"sidebar\"", layout);
    }

    [Fact]
    public void Layout_TieneSidebarOverlayConId()
    {
        var layout = ReadLayout();
        Assert.Contains("id=\"sidebarOverlay\"", layout);
    }

    [Fact]
    public void Layout_TieneToggleSidebarParaMobile()
    {
        var layout = ReadLayout();
        Assert.Contains("id=\"toggleSidebar\"", layout);
        Assert.Contains("aria-label=\"Abrir/cerrar menú\"", layout);
    }

    [Fact]
    public void Layout_TieneCollapseSidebarParaDesktop()
    {
        var layout = ReadLayout();
        Assert.Contains("id=\"collapseSidebar\"", layout);
        Assert.Contains("id=\"collapseIcon\"", layout);
        Assert.Contains("aria-label=\"Colapsar/expandir sidebar\"", layout);
    }

    [Fact]
    public void Layout_MuestraLaVersionAlPieDelMenuLateral()
    {
        var layout = ReadLayout();
        var version = layout.IndexOf("data-version-erp>@VersionErp.Texto(Reloj.ZonaComercial)</p>", StringComparison.Ordinal);

        Assert.True(version > layout.IndexOf("</nav>", layout.IndexOf("<aside id=\"sidebar\"", StringComparison.Ordinal), StringComparison.Ordinal),
            "la versión va después del menú");
        Assert.True(version < layout.IndexOf("</aside>", StringComparison.Ordinal), "la versión va dentro de la barra lateral");
    }

    [Fact]
    public void Layout_TieneHeader()
    {
        var layout = ReadLayout();
        Assert.Contains("<header ", layout);
        Assert.Contains("</header>", layout);
    }

    [Fact]
    public void Layout_TieneMainContenido()
    {
        var layout = ReadLayout();
        Assert.Contains("<main ", layout);
        Assert.Contains("</main>", layout);
    }

    [Fact]
    public void Layout_TieneRenderBody()
    {
        var layout = ReadLayout();
        Assert.Contains("@RenderBody()", layout);
    }

    [Fact]
    public void Layout_TieneRenderSectionScripts()
    {
        var layout = ReadLayout();
        Assert.Contains("RenderSectionAsync(\"Scripts\"", layout);
    }

    [Fact]
    public void Layout_TieneRenderSectionModals()
    {
        var layout = ReadLayout();
        Assert.Contains("RenderSectionAsync(\"Modals\"", layout);
    }

    [Fact]
    public void Layout_TieneRenderSectionStyles()
    {
        var layout = ReadLayout();
        Assert.Contains("RenderSection(\"Styles\"", layout);
    }

    [Fact]
    public void Layout_TieneAntiforgeryEnLogoutForm()
    {
        // El form de logout usa POST identity — el antiforgery lo provee ASP.NET Identity.
        // Si se elimina el form, scripts de logout dejarán de funcionar.
        var layout = ReadLayout();
        Assert.Contains("asp-area=\"Identity\"", layout);
        Assert.Contains("asp-page=\"/Account/Logout\"", layout);
        Assert.Contains("method=\"post\"", layout);
    }

    [Fact]
    public void Layout_TieneBtnOpenTicketPanel()
    {
        // ticket-panel.js escucha este ID para abrir el panel lateral.
        // Romper este ID desconecta el botón del header del panel.
        var layout = ReadLayout();
        Assert.Contains("id=\"btn-open-ticket-panel\"", layout);
    }

    [Fact]
    public void Layout_TieneDataOpenTicketModal()
    {
        // El botón flotante de reporte y _TicketPanel usan [data-open-ticket-modal].
        var layout = ReadLayout();
        Assert.Contains("data-open-ticket-modal", layout);
    }

    // ── Landmarks y recursos (GLOB-01B) ──────────────────────────────────

    [Fact]
    public void Layout_ElHeaderQuedaFueraDeMain()
    {
        // "Ir al contenido principal" apunta a <main>: si envuelve al header, no saltea nada.
        var layout = ReadLayout();
        var main = layout.IndexOf("<main id=\"main-content\"", StringComparison.Ordinal);
        Assert.True(layout.IndexOf("</header>", StringComparison.Ordinal) < main, "el header debe cerrar antes de <main>");
        Assert.True(layout.IndexOf("@RenderBody()", StringComparison.Ordinal) > main);
    }

    [Fact]
    public void Layout_NoPideRecursosAServidoresExternos()
    {
        var layout = ReadLayout();
        Assert.DoesNotContain("href=\"http", layout);
        Assert.DoesNotContain("src=\"http", layout);
    }

    // ── _Layout.cshtml: scripts globales ─────────────────────────────────

    [Fact]
    public void Layout_CargaJquery()
    {
        var layout = ReadLayout();
        Assert.Contains("jquery.min.js", layout);
    }

    [Fact]
    public void Layout_CargaSharedUiJs()
    {
        var layout = ReadLayout();
        Assert.Contains("shared-ui.js", layout);
    }

    [Fact]
    public void Layout_CargaLayoutJs()
    {
        var layout = ReadLayout();
        Assert.Contains("layout.js", layout);
    }

    [Fact]
    public void Layout_CargaLayoutJsDespuesDeSharedUiJs()
    {
        // El orden importa: layout.js depende de que jQuery y shared-ui.js ya estén cargados.
        var layout = ReadLayout();
        // Se busca la ruta del <script>, no el nombre suelto: un comentario del layout puede mencionar "layout.js".
        var posSharedUi = layout.IndexOf("~/js/shared-ui.js", StringComparison.Ordinal);
        var posLayoutJs = layout.IndexOf("~/js/layout.js", StringComparison.Ordinal);
        Assert.True(posSharedUi < posLayoutJs, "shared-ui.js debe cargarse antes que layout.js");
    }

    // ── _Layout.cshtml: CSS global ────────────────────────────────────────

    [Fact]
    public void Layout_CargaTailwindCss()
    {
        var layout = ReadLayout();
        Assert.Contains("tailwind.css", layout);
    }

    [Fact]
    public void Layout_CargaLayoutCss()
    {
        var layout = ReadLayout();
        Assert.Contains("layout.css", layout);
    }

    [Fact]
    public void Layout_CargaSharedComponentsCss()
    {
        var layout = ReadLayout();
        Assert.Contains("shared-components.css", layout);
    }

    // ── _Layout.cshtml: permisos/roles ────────────────────────────────────

    [Fact]
    public void Layout_UsaHelperTienePermiso()
    {
        var layout = ReadLayout();
        Assert.Contains("User.TienePermiso(", layout);
    }

    [Fact]
    public void Layout_UsaHelperTieneCualquierPermiso()
    {
        var layout = ReadLayout();
        Assert.Contains("User.TieneCualquierPermiso(", layout);
    }

    // ── _ConfirmModal.cshtml: contratos críticos ──────────────────────────

    [Fact]
    public void ConfirmModal_TieneIdConfirmModal()
    {
        var modal = ReadShared("_ConfirmModal.cshtml");
        Assert.Contains("id=\"confirmModal\"", modal);
    }

    [Fact]
    public void ConfirmModal_EsDialogNativoSinSemanticaManual()
    {
        var modal = ReadShared("_ConfirmModal.cshtml");
        Assert.Contains("<dialog id=\"confirmModal\"", modal);
        Assert.DoesNotContain("role=\"dialog\"", modal);
        Assert.DoesNotContain("aria-modal", modal);
        Assert.Contains("showModal()", ReadJs("shared-ui.js"));
    }

    [Fact]
    public void ConfirmModal_TieneIdConfirmModalBody()
    {
        var modal = ReadShared("_ConfirmModal.cshtml");
        Assert.Contains("id=\"confirmModalBody\"", modal);
    }

    [Fact]
    public void ConfirmModal_TieneIdConfirmModalAction()
    {
        // shared-ui.js rotula este botón y ejecuta desde él el callback vigente.
        var modal = ReadShared("_ConfirmModal.cshtml");
        Assert.Contains("id=\"confirmModalAction\"", modal);
    }

    [Fact]
    public void ConfirmModal_TieneDataConfirmModalClose()
    {
        // shared-ui.js delega cierres a [data-confirm-modal-close].
        var modal = ReadShared("_ConfirmModal.cshtml");
        Assert.Contains("data-confirm-modal-close", modal);
    }

    // ── shared-ui.js: contratos de API global ─────────────────────────────

    [Fact]
    public void SharedUiJs_ExponeWindowTheBury()
    {
        var js = ReadJs("shared-ui.js");
        Assert.Contains("window.TheBury", js);
    }

    [Fact]
    public void SharedUiJs_ExponeOpenConfirmModal()
    {
        var js = ReadJs("shared-ui.js");
        Assert.Contains("window.openConfirmModal", js);
    }

    [Fact]
    public void SharedUiJs_ExponeCloseConfirmModal()
    {
        var js = ReadJs("shared-ui.js");
        Assert.Contains("window.closeConfirmModal", js);
    }

    [Fact]
    public void SharedUiJs_TieneFormatCurrency()
    {
        var js = ReadJs("shared-ui.js");
        Assert.Contains("TheBury.formatCurrency", js);
        Assert.Contains("es-AR", js);
        Assert.Contains("ARS", js);
    }

    [Fact]
    public void SharedUiJs_TieneAutoDismissToasts()
    {
        var js = ReadJs("shared-ui.js");
        Assert.Contains("TheBury.autoDismissToasts", js);
        Assert.Contains(".toast-msg", js);
        Assert.Contains("[id^=\"toast-\"]", js);
    }

    [Fact]
    public void SharedUiJs_TieneConfirmAction()
    {
        var js = ReadJs("shared-ui.js");
        Assert.Contains("TheBury.confirmAction", js);
        Assert.Contains("openConfirmModal", js);
    }

    [Fact]
    public void SharedUiJs_TieneNormalizeText()
    {
        var js = ReadJs("shared-ui.js");
        Assert.Contains("TheBury.normalizeText", js);
        Assert.Contains("normalize('NFD')", js);
    }

    // ── layout.js: contratos de IDs críticos ─────────────────────────────

    [Fact]
    public void LayoutJs_ReferenciaSidebarId()
    {
        var js = ReadJs("layout.js");
        Assert.Contains("getElementById('sidebar')", js);
    }

    [Fact]
    public void LayoutJs_ReferenciaSidebarOverlayId()
    {
        var js = ReadJs("layout.js");
        Assert.Contains("getElementById('sidebarOverlay')", js);
    }

    [Fact]
    public void LayoutJs_ReferenciaToggleSidebarId()
    {
        var js = ReadJs("layout.js");
        Assert.Contains("getElementById('toggleSidebar')", js);
    }

    [Fact]
    public void LayoutJs_ReferenciaCollapseSidebarId()
    {
        var js = ReadJs("layout.js");
        Assert.Contains("getElementById('collapseSidebar')", js);
    }

    [Fact]
    public void LayoutJs_UsaLocalStorageKeySidebarCollapsed()
    {
        var js = ReadJs("layout.js");
        Assert.Contains("sidebar-collapsed", js);
        Assert.Contains("localStorage", js);
    }

    [Fact]
    public void LayoutJs_AplicaClaseCollapsedAlSidebar()
    {
        var js = ReadJs("layout.js");
        Assert.Contains("classList.add('collapsed')", js);
        Assert.Contains("classList.remove('collapsed')", js);
    }

    [Fact]
    public void LayoutJs_AplicaClaseOpenAlSidebar()
    {
        var js = ReadJs("layout.js");
        Assert.Contains("classList.add('open')", js);
        Assert.Contains("classList.remove('open')", js);
    }

    [Fact]
    public void LayoutJs_AplicaClaseActiveAlOverlay()
    {
        var js = ReadJs("layout.js");
        Assert.Contains("classList.add('active')", js);
        Assert.Contains("classList.remove('active')", js);
    }

    // ── layout.css: clases críticas usadas por layout.js ─────────────────

    [Fact]
    public void LayoutCss_DefineSidebarId()
    {
        var css = ReadCss("layout.css");
        Assert.Contains("#sidebar", css);
    }

    [Fact]
    public void LayoutCss_DefineSidebarCollapsedClass()
    {
        var css = ReadCss("layout.css");
        Assert.Contains("#sidebar.collapsed", css);
    }

    [Fact]
    public void LayoutCss_DefineSidebarOpenClass()
    {
        var css = ReadCss("layout.css");
        Assert.Contains("#sidebar.open", css);
    }

    [Fact]
    public void LayoutCss_DefineSidebarOverlayActive()
    {
        var css = ReadCss("layout.css");
        Assert.Contains("#sidebarOverlay.active", css);
    }

    // ── Inicio: el logo reemplaza al item Dashboard del sidebar ───────────

    [Fact]
    public void Layout_LogoLlevaAInicio_SinItemDashboardEnSidebar()
    {
        var layout = ReadLayout();
        Assert.Contains("title=\"TheBuryProject — Inicio\"", layout);
        Assert.DoesNotContain("title=\"Dashboard\"", layout);
        Assert.DoesNotContain("isDashboardActive", layout);
    }

    [Fact]
    public void Layout_MenuUsuarioEnHeader_ConSistemasYCerrarSesion()
    {
        var layout = ReadLayout();
        var menu = layout.Substring(layout.IndexOf("data-user-menu", StringComparison.Ordinal));
        Assert.Contains("asp-controller=\"Seguridad\"", menu);
        // Configuración entra por su Inicio (o por la única sección que el usuario puede abrir).
        Assert.Contains("asp-controller=\"Configuracion\" asp-action=\"Index\"", menu);
        Assert.Contains("asp-controller=\"Ticket\"", menu);
        Assert.Contains("/Account/Logout", menu);
    }

    // ── UI-4C: contratos de accesibilidad mobile ──────────────────────────

    [Fact]
    public void Layout_TieneAriaExpandedEnToggleSidebar()
    {
        // layout.js sincroniza aria-expanded al abrir/cerrar el sidebar mobile.
        var layout = ReadLayout();
        Assert.Contains("aria-expanded=\"false\"", layout);
    }

    [Fact]
    public void Layout_TieneAriaControlsEnToggleSidebar()
    {
        // aria-controls vincula el botón hamburguesa con el sidebar para lectores de pantalla.
        var layout = ReadLayout();
        Assert.Contains("aria-controls=\"sidebar\"", layout);
    }

    [Fact]
    public void Layout_TieneSkipLink()
    {
        // Skip-link permite a usuarios de teclado saltar la navegación lateral al contenido.
        var layout = ReadLayout();
        Assert.Contains("skip-link", layout);
        Assert.Contains("href=\"#main-content\"", layout);
    }

    [Fact]
    public void Layout_TieneMainContentId()
    {
        // id="main-content" es el destino del skip-link y del role implícito de <main>.
        var layout = ReadLayout();
        Assert.Contains("id=\"main-content\"", layout);
    }

    [Fact]
    public void Layout_TieneAriaCurrentEnNavLinks()
    {
        // NavCurrent() aplica aria-current="page" al ítem activo en el sidebar.
        var layout = ReadLayout();
        Assert.Contains("aria-current=", layout);
        Assert.Contains("NavCurrent(", layout);
    }

    [Fact]
    public void LayoutJs_SincronizaAriaExpanded()
    {
        // openSidebar/closeSidebar actualizan aria-expanded en el botón toggle.
        var js = ReadJs("layout.js");
        Assert.Contains("setAttribute('aria-expanded'", js);
    }

    [Fact]
    public void LayoutJs_CierraConEscape()
    {
        // Escape cierra el sidebar mobile — accesibilidad teclado básica.
        var js = ReadJs("layout.js");
        Assert.Contains("'Escape'", js);
    }

    [Fact]
    public void LayoutJs_DevuelveFocoAlCerrarMobile()
    {
        // Al cerrar el sidebar, el foco vuelve al botón que lo abrió.
        var js = ReadJs("layout.js");
        Assert.Contains("toggleBtn?.focus()", js);
    }

    [Fact]
    public void LayoutCss_TieneSkipLink()
    {
        // El skip-link es invisible hasta recibir foco — requiere estilo en layout.css.
        var css = ReadCss("layout.css");
        Assert.Contains(".skip-link", css);
    }

    // ── Notificaciones (campana del header) ──────────────────────────────

    [Theory]
    [InlineData("notificacionesBadge")]
    [InlineData("notificacionesPanel")]
    [InlineData("marcarTodasLeidasBtn")]
    [InlineData("noNotificacionesMsg")]
    [InlineData("notificacionesLista")]
    [InlineData("btn-open-notificaciones")]
    public void Layout_TieneElementosQueExigeNotificacionesJs(string id)
    {
        // Contrato: notificaciones.js busca estos ids por getElementById; sin ellos nadie ve las notificaciones.
        Assert.Contains($"id=\"{id}\"", ReadLayout());
        Assert.Contains($"'{id}'", ReadJs("notificaciones.js"));
    }

    [Fact]
    public void Layout_CampanaNotificacionesEsAccesibleYSeProtegePorPermiso()
    {
        var layout = ReadLayout();
        var bell = layout.IndexOf("id=\"btn-open-notificaciones\"", StringComparison.Ordinal);
        Assert.True(bell > 0);
        var ventana = layout.Substring(bell, 500);
        Assert.Contains("aria-label=\"Notificaciones\"", ventana);
        Assert.Contains("aria-expanded=\"false\"", ventana);
        Assert.Contains("aria-controls=\"notificacionesPanel\"", ventana);
        var antes = layout.Substring(0, bell);
        Assert.Contains("@if (canViewNotifications)", antes.Substring(antes.LastIndexOf("@if (", StringComparison.Ordinal)));
    }

    [Fact]
    public void NotificacionesJs_InsertaContenidoConTextContentYValidaDestino()
    {
        var js = ReadJs("notificaciones.js");
        Assert.DoesNotContain("innerHTML", js);
        Assert.Contains("textContent", js);
        Assert.Contains("window.location.origin", js);
        Assert.Contains("NotificacionesActualizadas", js);   // evento real que emite NotificacionService
    }

    // ── Helpers ──────────────────────────────────────────────────────────

    private static string ReadLayout() =>
        File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Shared", "_Layout.cshtml"));

    private static string ReadShared(string filename) =>
        File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Shared", filename));

    private static string ReadJs(string filename) =>
        File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", filename));

    private static string ReadCss(string filename) =>
        File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "css", filename));

    private static string FindRepoRoot()
    {
        var current = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (current != null)
        {
            if (File.Exists(Path.Combine(current.FullName, "TheBuryProyect.csproj")))
                return current.FullName;
            current = current.Parent;
        }
        throw new DirectoryNotFoundException("No se encontró la raíz del repositorio.");
    }
}
