using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheBuryProject.Filters;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Controllers
{
    /// <summary>
    /// D-03: libro administrativo de cuentas por pagar. Ver = cuentasporpagar.view; registrar comprobantes =
    /// cuentasporpagar.createinvoice; registrar pagos y aplicar notas de crédito = cuentasporpagar.pay;
    /// anular (comprobantes, pagos y aplicaciones) = cuentasporpagar.cancel. Toda regla de negocio vive en
    /// <see cref="ICuentaPorPagarService"/>; el controller solo coordina.
    /// </summary>
    [Authorize]
    [PermisoRequerido(Modulo = "cuentasporpagar", Accion = "view")]
    public class CuentaPorPagarController : Controller
    {
        private readonly ICuentaPorPagarService _service;
        private readonly ICurrentUserService _currentUser;
        private readonly ITesoreriaService _tesoreria;

        public CuentaPorPagarController(ICuentaPorPagarService service, ICurrentUserService currentUser, ITesoreriaService tesoreria)
        {
            _service = service;
            _currentUser = currentUser;
            _tesoreria = tesoreria;
        }

        // ---------- listados y consultas ----------

        // Con parcial=true responde solo la región de resultados: la búsqueda en vivo (erp-listado.js) la reemplaza.
        [HttpGet]
        public async Task<IActionResult> Index(FiltroComprobantesProveedor filtro, bool parcial = false)
        {
            filtro ??= new FiltroComprobantesProveedor();
            var vm = new CuentaPorPagarIndexViewModel
            {
                Filtro = filtro,
                Listado = await _service.ListarComprobantesAsync(filtro),
                Proveedores = await _service.ObtenerProveedoresAsync(),
                PuedeRegistrarComprobantes = User.TienePermiso("cuentasporpagar", "createinvoice"),
                PuedeRegistrarPagos = User.TienePermiso("cuentasporpagar", "pay")
            };
            if (parcial)
                return PartialView("_CxpResultados", vm);

            // S-02: «Le debés» no depende de la búsqueda ni del estado: solo del proveedor elegido (o de todos).
            vm.Deuda = await _service.ObtenerDeudaAsync(filtro.ProveedorId);
            return View("Index_tw", vm);
        }

        [HttpGet]
        public async Task<IActionResult> Detalle(int id, string? returnUrl)
        {
            var detalle = await _service.ObtenerComprobanteAsync(id);
            RecordarVuelta(returnUrl);
            return detalle is null ? NotFound() : View("Detalle_tw", detalle);
        }

        [HttpGet]
        public async Task<IActionResult> Pago(int id, string? returnUrl)
        {
            var pago = await _service.ObtenerPagoAsync(id);
            RecordarVuelta(returnUrl);
            return pago is null ? NotFound() : View("Pago_tw", pago);
        }

        [HttpGet]
        public async Task<IActionResult> EstadoCuenta(int proveedorId)
        {
            var cuenta = await _service.ObtenerEstadoCuentaAsync(proveedorId);
            if (cuenta is null)
                return NotFound();

            return View("EstadoCuenta_tw", new EstadoCuentaViewModel
            {
                Cuenta = cuenta,
                Pendientes = await _service.ObtenerPendientesAsync(proveedorId),
                Pagos = await _service.ListarPagosAsync(proveedorId),
                Anticipos = await _service.ListarAnticiposAsync(proveedorId),
                PuedeRegistrarComprobantes = User.TienePermiso("cuentasporpagar", "createinvoice"),
                PuedeRegistrarPagos = User.TienePermiso("cuentasporpagar", "pay"),
                Deuda = await _service.ObtenerDeudaAsync(proveedorId)
            });
        }

        [HttpGet]
        public async Task<IActionResult> Antiguedad(int? proveedorId)
        {
            return View("Antiguedad_tw", new AntiguedadDeudaViewModel
            {
                Antiguedad = await _service.ObtenerAntiguedadAsync(proveedorId),
                Proveedores = await _service.ObtenerProveedoresAsync(),
                ProveedorId = proveedorId,
                Deuda = await _service.ObtenerDeudaAsync(proveedorId)
            });
        }

        // ---------- comprobantes ----------

        // A-1 (tanda 5): sin el paso «¿De qué proveedor?». Sin proveedor (también la dirección vieja de ese paso) se abre el
        // formulario con el buscador; con una orden, el proveedor es el de la orden y «Volver» lleva a la orden aunque no venga
        // returnUrl.
        [HttpGet]
        [PermisoRequerido(Modulo = "cuentasporpagar", Accion = "createinvoice")]
        public async Task<IActionResult> Crear(int? proveedorId, int? ordenCompraId, TipoComprobanteProveedor tipo = TipoComprobanteProveedor.Factura,
            string? returnUrl = null)
        {
            RecordarVuelta(returnUrl);
            if (!proveedorId.HasValue && ordenCompraId.HasValue)
                proveedorId = await _service.ObtenerProveedorDeOrdenCompraAsync(ordenCompraId.Value);

            var datos = new ComprobanteProveedorRequest
            {
                ProveedorId = proveedorId ?? 0,
                OrdenCompraId = ordenCompraId,
                Tipo = tipo
            };
            var vm = await ArmarFormularioComprobanteAsync(datos);
            if (vm.Orden is { } orden && ViewData[VueltaAlLugar.Parametro] is null && User.TienePermiso("ordenescompra", "view"))
                RecordarVuelta(Url.Action("Details", "OrdenCompra", new { id = orden.Id }));
            return View("Crear_tw", vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "cuentasporpagar", Accion = "createinvoice")]
        public async Task<IActionResult> Crear(ComprobanteProveedorRequest datos, string? returnUrl)
        {
            RecordarVuelta(returnUrl);
            if (!ModelState.IsValid)
            {
                ViewBag.Errores = ErroresDelFormulario();
                return View("Crear_tw", await ArmarFormularioComprobanteAsync(datos));
            }

            var resultado = await _service.RegistrarComprobanteAsync(datos, _currentUser.GetUsername());
            if (!resultado.Ok)
            {
                ViewBag.Error = resultado.Error;
                return View("Crear_tw", await ArmarFormularioComprobanteAsync(datos));
            }

            var registrado = await ComprobanteAsync(resultado.Id) is { } nuevo
                ? CuentaPorPagarUiHelper.NombreComprobante(nuevo)
                : "el comprobante";
            // «… de Distribuidora S.A.» ya termina en punto: no se agrega otro.
            var registraste = CuentaPorPagarUiHelper.Frase("Registraste " + registrado);
            var vuelta = Url.GetSafeReturnUrl(returnUrl);

            // Tanda 5: una nota de crédito nueva se usa enseguida si el proveedor tiene facturas con saldo; la vuelta es la del alta
            // (la orden o el returnUrl recibido) y, sin vuelta, no se manda ninguna.
            if (datos.Tipo == TipoComprobanteProveedor.NotaCredito && User.TienePermiso("cuentasporpagar", "pay")
                && (await _service.ObtenerPendientesAsync(datos.ProveedorId)).Count > 0)
            {
                TempData["Success"] = registraste + " Ahora podés usarla en sus facturas.";
                return RedirectToAction(nameof(ImputarNotaCredito), new { id = resultado.Id, returnUrl = vuelta });
            }

            TempData["Success"] = registraste;

            // La factura de una orden vuelve a la orden: tal como estaba si de ahí se vino, o a su ficha.
            if (datos.OrdenCompraId is { } ordenId && User.TienePermiso("ordenescompra", "view"))
            {
                var fichaDeLaOrden = Url.Action("Details", "OrdenCompra", new { id = ordenId });
                return vuelta is not null && string.Equals(vuelta.Split('?', '#')[0], fichaDeLaOrden, StringComparison.OrdinalIgnoreCase)
                    ? LocalRedirect(vuelta)
                    : RedirectToAction("Details", "OrdenCompra", new { id = ordenId });
            }
            return IrConLaVuelta(nameof(Detalle), resultado.Id, returnUrl);
        }

        // B-3: los comprobantes ya cargados con los mismos dígitos significativos (mismo proveedor y tipo). Solo avisa; el alta no cambia.
        [HttpGet]
        [PermisoRequerido(Modulo = "cuentasporpagar", Accion = "createinvoice")]
        public async Task<IActionResult> ComprobantesParecidos(int proveedorId, TipoComprobanteProveedor tipo, string? numero)
        {
            var parecidos = await _service.BuscarComprobantesParecidosAsync(proveedorId, tipo, numero);
            Response.Headers.CacheControl = "no-store";
            return Json(parecidos.Select(p => new
            {
                id = p.Id,
                texto = ComprobanteParecidoUi.Aviso(p),
                url = Url.Action(nameof(Detalle), new { id = p.Id })
            }));
        }

        // Sin orden, el campo «Orden de compra (opcional)» muestra las del proveedor elegido en el buscador.
        [HttpGet]
        [PermisoRequerido(Modulo = "cuentasporpagar", Accion = "createinvoice")]
        public async Task<IActionResult> OrdenesDelProveedor(int proveedorId)
        {
            var ordenes = proveedorId > 0 ? await _service.ObtenerOrdenesCompraAsync(proveedorId) : new List<OrdenCompraOpcion>();
            Response.Headers.CacheControl = "no-store";
            return Json(ordenes.Select(o => new { id = o.Id, numero = o.Numero }));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "cuentasporpagar", Accion = "cancel")]
        public async Task<IActionResult> Anular(int id, string? motivo, string? returnUrl)
        {
            var resultado = await _service.AnularComprobanteAsync(id, motivo, _currentUser.GetUsername());
            Avisar(resultado, await ComprobanteAsync(id) is { } anulado
                ? CuentaPorPagarUiHelper.Frase($"Anulaste {CuentaPorPagarUiHelper.NombreComprobante(anulado)}")
                : "Anulaste el comprobante.");
            // S-11 (tanda 5): se queda en el comprobante, que conserva su vuelta al lugar de origen.
            return IrConLaVuelta(nameof(Detalle), id, returnUrl);
        }

        // ---------- pagos ----------

        // Tanda 3 de Proveedores: «Pagar facturas», uno de los dos modos de «Registrar pago» (el otro es Anticipar, «Adelantar dinero»).
        // Con comprobanteId y sin proveedor (desde el comprobante o la orden), el proveedor es el del comprobante; esa factura va primera
        // y con su saldo cargado.
        [HttpGet]
        [PermisoRequerido(Modulo = "cuentasporpagar", Accion = "pay")]
        public async Task<IActionResult> Pagar(int? proveedorId, int? comprobanteId, string? returnUrl)
        {
            RecordarVuelta(returnUrl);
            if (!proveedorId.HasValue && comprobanteId.HasValue)
                proveedorId = (await _service.ObtenerComprobanteAsync(comprobanteId.Value))?.Cabecera.ProveedorId;

            var datos = new PagoProveedorRequest
            {
                ProveedorId = proveedorId ?? 0,
                ClaveIdempotencia = Guid.NewGuid().ToString("N")
            };
            var vm = await ArmarFormularioPagoAsync(datos, alAbrir: true, comprobanteId);
            if (comprobanteId.HasValue)
            {
                var elegido = vm.Pendientes.FirstOrDefault(p => p.Id == comprobanteId.Value);
                if (elegido is not null)
                {
                    vm.ComprobanteId = elegido.Id;
                    datos.Monto = elegido.SaldoPendiente;
                    datos.Imputaciones = vm.Pendientes
                        .Select(p => new ImputacionRequest
                        { ComprobanteId = p.Id, Monto = p.Id == elegido.Id ? p.SaldoPendiente : null })
                        .ToList();
                }
            }
            return View("Pagar_tw", vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "cuentasporpagar", Accion = "pay")]
        public async Task<IActionResult> Pagar(PagoProveedorRequest datos, string? returnUrl)
        {
            RecordarVuelta(returnUrl);
            if (!ModelState.IsValid)
            {
                ViewBag.Errores = ErroresDelFormulario();
                return View("Pagar_tw", await ArmarFormularioPagoAsync(datos, alAbrir: false));
            }

            var resultado = await _service.RegistrarPagoAsync(datos, _currentUser.GetUsername());
            if (!resultado.Ok)
            {
                ViewBag.Error = resultado.Error;
                return View("Pagar_tw", await ArmarFormularioPagoAsync(datos, alAbrir: false));
            }

            TempData["Success"] = resultado.YaRegistrado
                ? "Ese pago ya estaba registrado; no se duplicó."
                : await PagoAsync(resultado.Id) is { } pago
                    ? CuentaPorPagarUiHelper.Frase($"Registraste el pago de {CuentaPorPagarUiHelper.Moneda(pago.Monto)} a {pago.ProveedorNombre}")
                    : "Registraste el pago.";
            return IrConLaVuelta(nameof(Pago), resultado.Id, returnUrl);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "cuentasporpagar", Accion = "cancel")]
        public async Task<IActionResult> AnularPago(int id, string? motivo, string? returnUrl)
        {
            var resultado = await _service.AnularPagoAsync(id, motivo, _currentUser.GetUsername());
            Avisar(resultado, await PagoAsync(id) is { } pago
                ? $"Anulaste el pago de {CuentaPorPagarUiHelper.Moneda(pago.Monto)} a {pago.ProveedorNombre}: los saldos fueron restituidos."
                : "Anulaste el pago: los saldos fueron restituidos.");
            return IrConLaVuelta(nameof(Pago), id, returnUrl);
        }

        // ---------- anticipos (Tesorería administrativa) ----------

        [HttpGet]
        public async Task<IActionResult> Anticipo(int id, string? returnUrl)
        {
            var anticipo = await _service.ObtenerAnticipoAsync(id);
            RecordarVuelta(returnUrl);
            return anticipo is null ? NotFound() : View("Anticipo_tw", anticipo);
        }

        // Tanda 3 de Proveedores: «Adelantar dinero», el otro modo de «Registrar pago» (CXP-16). Envía a Anticipar, como siempre.
        [HttpGet]
        [PermisoRequerido(Modulo = "cuentasporpagar", Accion = "pay")]
        public async Task<IActionResult> Anticipar(int? proveedorId, string? returnUrl)
        {
            RecordarVuelta(returnUrl);
            var datos = new AnticipoProveedorRequest { ProveedorId = proveedorId ?? 0, ClaveIdempotencia = Guid.NewGuid().ToString("N") };
            return View("Anticipar_tw", await ArmarFormularioAnticipoAsync(datos, alAbrir: true));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "cuentasporpagar", Accion = "pay")]
        public async Task<IActionResult> Anticipar(AnticipoProveedorRequest datos, string? returnUrl)
        {
            RecordarVuelta(returnUrl);
            if (!ModelState.IsValid)
            {
                ViewBag.Errores = ErroresDelFormulario();
                return View("Anticipar_tw", await ArmarFormularioAnticipoAsync(datos, alAbrir: false));
            }

            var resultado = await _service.RegistrarAnticipoAsync(datos, _currentUser.GetUsername());
            if (!resultado.Ok)
            {
                ViewBag.Error = resultado.Error;
                return View("Anticipar_tw", await ArmarFormularioAnticipoAsync(datos, alAbrir: false));
            }

            TempData["Success"] = resultado.YaRegistrado
                ? "Ese adelanto ya estaba registrado; no se duplicó."
                : await AnticipoAsync(resultado.Id) is { } anticipo
                    ? CuentaPorPagarUiHelper.Frase($"Registraste el adelanto de {CuentaPorPagarUiHelper.Moneda(anticipo.Monto)} a {anticipo.ProveedorNombre}")
                    : "Registraste el adelanto.";
            return IrConLaVuelta(nameof(Anticipo), resultado.Id, returnUrl);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "cuentasporpagar", Accion = "cancel")]
        public async Task<IActionResult> AnularAnticipo(int id, string? motivo, string? returnUrl)
        {
            var resultado = await _service.AnularAnticipoAsync(id, motivo, _currentUser.GetUsername());
            Avisar(resultado, await AnticipoAsync(id) is { } anticipo
                ? CuentaPorPagarUiHelper.Frase($"Anulaste el anticipo de {CuentaPorPagarUiHelper.Moneda(anticipo.Monto)} a {anticipo.ProveedorNombre}")
                : "Anulaste el anticipo.");
            return IrConLaVuelta(nameof(Anticipo), id, returnUrl);
        }

        [HttpGet]
        [PermisoRequerido(Modulo = "cuentasporpagar", Accion = "pay")]
        public async Task<IActionResult> AplicarAnticipo(int id, string? returnUrl)
        {
            RecordarVuelta(returnUrl);
            var vm = await ArmarAplicacionAnticipoAsync(id, null, Guid.NewGuid().ToString("N"));
            return vm is null ? NotFound() : View("AplicarAnticipo_tw", vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "cuentasporpagar", Accion = "pay")]
        public async Task<IActionResult> AplicarAnticipo(int id, List<ImputacionRequest> imputaciones, string? claveIdempotencia, string? returnUrl)
        {
            RecordarVuelta(returnUrl);
            if (!ModelState.IsValid)
            {
                var invalido = await ArmarAplicacionAnticipoAsync(id, imputaciones, claveIdempotencia);
                if (invalido is null)
                    return NotFound();
                ViewBag.Errores = ErroresDelFormulario();
                return View("AplicarAnticipo_tw", invalido);
            }

            var resultado = await _service.AplicarAnticipoAsync(id, imputaciones ?? new(), claveIdempotencia, _currentUser.GetUsername());
            if (!resultado.Ok)
            {
                var vm = await ArmarAplicacionAnticipoAsync(id, imputaciones, claveIdempotencia);
                if (vm is null)
                    return NotFound();
                ViewBag.Error = resultado.Error;
                return View("AplicarAnticipo_tw", vm);
            }

            TempData["Success"] = resultado.YaRegistrado
                ? "Ese uso ya estaba registrado; no se duplicó."
                : await AnticipoAsync(id) is { } aplicado
                    ? CuentaPorPagarUiHelper.Frase($"Usaste el adelanto de {CuentaPorPagarUiHelper.Moneda(aplicado.Monto)} en facturas de {aplicado.ProveedorNombre}")
                    : "Usaste el adelanto en las facturas.";
            // S-10(b): se vuelve adonde se estaba (desde el pago, al pago con los saldos nuevos); sin vuelta, al anticipo.
            return this.VolverO(returnUrl, RedirectToAction(nameof(Anticipo), new { id }));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "cuentasporpagar", Accion = "cancel")]
        public async Task<IActionResult> AnularAplicacionAnticipo(int id, int anticipoId, string? motivo, string? returnUrl)
        {
            var resultado = await _service.AnularAplicacionAnticipoAsync(id, motivo, _currentUser.GetUsername());
            // El destino es siempre el anticipo al que realmente pertenece la aplicación, nunca un id arbitrario del POST.
            var anticipo = await _service.ObtenerAnticipoAsync(anticipoId);
            var aplicacion = anticipo?.Aplicaciones.FirstOrDefault(a => a.Id == id);
            Avisar(resultado, aplicacion is not null
                ? $"Anulaste la aplicación del anticipo a la factura {aplicacion.ComprobanteNumero} de {anticipo!.ProveedorNombre}: los saldos fueron restituidos."
                : "Anulaste la aplicación: los saldos fueron restituidos.");
            return aplicacion is not null
                ? IrConLaVuelta(nameof(Anticipo), anticipoId, returnUrl)
                : RedirectToAction(nameof(Index));
        }

        // ---------- notas de crédito ----------

        [HttpGet]
        [PermisoRequerido(Modulo = "cuentasporpagar", Accion = "pay")]
        public async Task<IActionResult> ImputarNotaCredito(int id, string? returnUrl)
        {
            RecordarVuelta(returnUrl);
            var vm = await ArmarImputacionNotaCreditoAsync(id, null, Guid.NewGuid().ToString("N"));
            return vm is null ? NotFound() : View("ImputarNotaCredito_tw", vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "cuentasporpagar", Accion = "pay")]
        public async Task<IActionResult> ImputarNotaCredito(int id, List<ImputacionRequest> imputaciones, string? claveIdempotencia, string? returnUrl)
        {
            RecordarVuelta(returnUrl);
            if (!ModelState.IsValid)
            {
                var invalido = await ArmarImputacionNotaCreditoAsync(id, imputaciones, claveIdempotencia);
                if (invalido is null)
                    return NotFound();
                ViewBag.Errores = ErroresDelFormulario();
                return View("ImputarNotaCredito_tw", invalido);
            }

            var resultado = await _service.ImputarNotaCreditoAsync(id, imputaciones ?? new(), claveIdempotencia, _currentUser.GetUsername());
            if (!resultado.Ok)
            {
                var vm = await ArmarImputacionNotaCreditoAsync(id, imputaciones, claveIdempotencia);
                if (vm is null)
                    return NotFound();
                ViewBag.Error = resultado.Error;
                return View("ImputarNotaCredito_tw", vm);
            }

            TempData["Success"] = resultado.YaRegistrado
                ? "Ese uso ya estaba registrado; no se duplicó."
                : await ComprobanteAsync(id) is { } nota
                    ? CuentaPorPagarUiHelper.Frase($"Usaste {CuentaPorPagarUiHelper.NombreComprobante(nota)}")
                    : "Usaste la nota de crédito.";
            // S-10(b): se vuelve adonde se estaba (desde el pago, al pago con los saldos nuevos); sin vuelta, a la nota de crédito.
            return this.VolverO(returnUrl, RedirectToAction(nameof(Detalle), new { id }));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "cuentasporpagar", Accion = "cancel")]
        public async Task<IActionResult> AnularImputacionNotaCredito(int id, int comprobanteId, string? motivo, string? returnUrl)
        {
            var resultado = await _service.AnularImputacionNotaCreditoAsync(id, motivo, _currentUser.GetUsername());

            // Se vuelve al comprobante desde el que se operó solo si realmente forma parte de la aplicación;
            // un comprobanteId arbitrario del POST no se usa como destino.
            var destino = comprobanteId;
            var partes = await _service.ObtenerComprobantesDeImputacionAsync(id);
            Avisar(resultado, partes is { } nc && await ComprobanteAsync(nc.NotaCreditoId) is { } nota
                ? $"Anulaste la aplicación de {CuentaPorPagarUiHelper.NombreComprobante(nota)}: los saldos fueron restituidos."
                : "Anulaste la aplicación: los saldos fueron restituidos.");
            if (partes is { } p && comprobanteId != p.NotaCreditoId && comprobanteId != p.ComprobanteId)
                destino = p.NotaCreditoId;
            else if (partes is null)
                return RedirectToAction(nameof(Index));

            return IrConLaVuelta(nameof(Detalle), destino, returnUrl);
        }

        // ---------- armado de pantallas ----------

        private async Task<ComprobanteProveedorFormViewModel> ArmarFormularioComprobanteAsync(ComprobanteProveedorRequest datos)
        {
            var vm = new ComprobanteProveedorFormViewModel { Datos = datos };
            if (datos.ProveedorId > 0)
            {
                vm.Proveedor = await _service.ObtenerProveedorDelComprobanteAsync(datos.ProveedorId);
                if (vm.Proveedor is not null)
                {
                    vm.OrdenesCompra = await _service.ObtenerOrdenesCompraAsync(datos.ProveedorId);
                    if (datos.OrdenCompraId is { } ordenId)
                        vm.Ordenes = await _service.ObtenerOrdenesParaFacturarAsync(ordenId);
                }
            }
            return vm;
        }

        private async Task<PagoProveedorFormViewModel> ArmarFormularioPagoAsync(PagoProveedorRequest datos, bool alAbrir, int? comprobanteId = null)
        {
            var vm = new PagoProveedorFormViewModel { Datos = datos, AlAbrir = alAbrir };
            if (await ArmarModoPagoAsync(vm, datos.ProveedorId))
            {
                // La factura elegida va primera; al volver de un rechazo, cada fila en el lugar en que se envió.
                vm.Pendientes = CuentaPorPagarUiHelper.OrdenPago(
                    await _service.ObtenerPendientesAsync(datos.ProveedorId), comprobanteId, datos.Imputaciones);
                vm.Reciente = AvisoOperacionRecienteViewModel.AlPagar(
                    await _service.ObtenerEgresoRecienteAsync(datos.ProveedorId), _currentUser.GetUsername());
            }
            if (string.IsNullOrWhiteSpace(datos.ClaveIdempotencia))
                datos.ClaveIdempotencia = Guid.NewGuid().ToString("N");
            return vm;
        }

        private async Task<AnticipoFormViewModel> ArmarFormularioAnticipoAsync(AnticipoProveedorRequest datos, bool alAbrir)
        {
            var vm = new AnticipoFormViewModel { Datos = datos, AlAbrir = alAbrir };
            if (await ArmarModoPagoAsync(vm, datos.ProveedorId))
            {
                vm.Reciente = AvisoOperacionRecienteViewModel.AlAnticipar(
                    await _service.ObtenerEgresoRecienteAsync(datos.ProveedorId), _currentUser.GetUsername());
            }
            if (string.IsNullOrWhiteSpace(datos.ClaveIdempotencia))
                datos.ClaveIdempotencia = Guid.NewGuid().ToString("N");
            return vm;
        }

        // Lo común a los dos modos de «Registrar pago»: el proveedor con su CUIT, «Le debés», lo que está a favor (P-02), los cheques y las
        // cuentas de pago, con la última que usó esta persona (S-03). false si no hay proveedor: la pantalla ofrece el buscador (S-04).
        private async Task<bool> ArmarModoPagoAsync(PagoProveedorModoViewModel vm, int proveedorId)
        {
            if (proveedorId <= 0 || await _service.ObtenerProveedorAsync(proveedorId) is not { } proveedor)
                return false;

            vm.Proveedor = proveedor;
            vm.ProveedorCuit = ValoresProvisionales.CuitParaMostrar(await _service.ObtenerCuitProveedorAsync(proveedorId));
            vm.Deuda = await _service.ObtenerDeudaAsync(proveedorId);
            vm.NotasCreditoAFavor = await _service.ObtenerNotasCreditoConSaldoAsync(proveedorId);
            vm.AnticiposAFavor = (await _service.ObtenerAnticiposConSaldoAsync(proveedorId))
                .OrderBy(a => a.Fecha).ThenBy(a => a.Id).ToList();
            vm.Cheques = await _service.ObtenerChequesAsync(proveedorId);
            vm.Origenes = await _tesoreria.ListarOrigenesAsync(soloActivos: true);
            vm.UltimoOrigenUsadoId = await _tesoreria.ObtenerUltimoOrigenUsadoAsync(_currentUser.GetUsername());
            return true;
        }

        // S-10(b): sin importes enviados (al abrir), la sugerencia: de la factura más vieja a la más nueva hasta agotar lo disponible. Si hace
        // poco se aplicó este saldo (B-1), no se sugiere nada: volver con «Atrás» y enviar no tiene que repetir la aplicación sin que se note.
        private static List<ImputacionRequest> ImportesAlAbrir(List<ImputacionRequest>? enviadas, List<ComprobanteProveedorItem> pendientes,
            decimal disponible, AvisoOperacionRecienteViewModel? reciente) =>
            enviadas ?? (reciente is null ? CuentaPorPagarUiHelper.SugerenciaSaldoAFavor(pendientes, disponible) : new List<ImputacionRequest>());

        private async Task<AplicarAnticipoViewModel?> ArmarAplicacionAnticipoAsync(
            int anticipoId, List<ImputacionRequest>? previas, string? clave)
        {
            var anticipo = await _service.ObtenerAnticipoAsync(anticipoId);
            if (anticipo is null)
                return null;

            var pendientes = await _service.ObtenerPendientesAsync(anticipo.ProveedorId);
            var reciente = AvisoOperacionRecienteViewModel.AlAplicar(
                await _service.ObtenerAplicacionRecienteDeAnticipoAsync(anticipoId), _currentUser.GetUsername());
            return new AplicarAnticipoViewModel
            {
                Anticipo = anticipo,
                Pendientes = pendientes,
                Imputaciones = ImportesAlAbrir(previas, pendientes, anticipo.Anulado ? 0m : anticipo.SaldoSinAplicar, reciente),
                ClaveIdempotencia = string.IsNullOrWhiteSpace(clave) ? Guid.NewGuid().ToString("N") : clave,
                Reciente = reciente
            };
        }

        private async Task<ImputarNotaCreditoViewModel?> ArmarImputacionNotaCreditoAsync(
            int notaCreditoId, List<ImputacionRequest>? previas, string? clave)
        {
            var nc = await _service.ObtenerComprobanteAsync(notaCreditoId);
            if (nc is null || nc.Cabecera.Tipo != TipoComprobanteProveedor.NotaCredito)
                return null;

            var pendientes = await _service.ObtenerPendientesAsync(nc.Cabecera.ProveedorId);
            var reciente = AvisoOperacionRecienteViewModel.AlAplicar(
                await _service.ObtenerAplicacionRecienteDeNotaCreditoAsync(notaCreditoId), _currentUser.GetUsername());
            var disponible = nc.Cabecera.Estado == EstadoComprobanteProveedor.Anulado ? 0m : nc.Cabecera.SaldoPendiente;
            return new ImputarNotaCreditoViewModel
            {
                NotaCredito = nc.Cabecera,
                Pendientes = pendientes,
                Imputaciones = ImportesAlAbrir(previas, pendientes, disponible, reciente),
                ClaveIdempotencia = string.IsNullOrWhiteSpace(clave) ? Guid.NewGuid().ToString("N") : clave,
                Reciente = reciente
            };
        }

        // S-11: la dirección de origen, solo si es local (si no, null), para «Cancelar», «‹ Volver a …» y el campo oculto del envío.
        private void RecordarVuelta(string? returnUrl) => ViewData[VueltaAlLugar.Parametro] = Url.GetSafeReturnUrl(returnUrl);

        // S-11: después de guardar se va adonde se iba (el comprobante, el pago o el anticipo), con la vuelta al lugar de origen.
        // Si el origen ya es esa misma pantalla (aplicar desde el anticipo o la nota de crédito), se vuelve a él tal como estaba,
        // con su propia vuelta: así la pantalla no ofrece volver a sí misma.
        private IActionResult IrConLaVuelta(string accion, int? id, string? returnUrl)
        {
            var vuelta = Url.GetSafeReturnUrl(returnUrl);
            var destino = Url.Action(accion, new { id });
            if (vuelta is not null && destino is not null
                && string.Equals(vuelta.Split('?', '#')[0], destino, StringComparison.OrdinalIgnoreCase))
                return LocalRedirect(vuelta);
            return RedirectToAction(accion, new { id, returnUrl = vuelta });
        }

        // P-34: los avisos nombran lo que se hizo. Se relee después de operar; si no está, el aviso queda sin nombre.
        private async Task<ComprobanteProveedorItem?> ComprobanteAsync(int? id) =>
            id is { } valor ? (await _service.ObtenerComprobanteAsync(valor))?.Cabecera : null;

        private async Task<PagoProveedorItem?> PagoAsync(int? id) =>
            id is { } valor ? await _service.ObtenerPagoAsync(valor) : null;

        private async Task<AnticipoProveedorItem?> AnticipoAsync(int? id) =>
            id is { } valor ? await _service.ObtenerAnticipoAsync(valor) : null;

        private void Avisar(ResultadoCxp resultado, string mensajeOk)
        {
            if (resultado.Ok)
                TempData["Success"] = mensajeOk;
            else
                TempData["Error"] = resultado.Error;
        }

        /// <summary>
        /// H-09: todos los errores de los datos recibidos, cada uno con su campo, para mostrarlos juntos (<c>_CxpAlertas</c>) y no
        /// de a uno por envío. No valida nada nuevo: son los que ya dejó el model binding.
        /// </summary>
        private List<ErrorFormularioCxp> ErroresDelFormulario()
        {
            var errores = ModelState
                .SelectMany(e => e.Value!.Errors.Select(x => new ErrorFormularioCxp(e.Key, x.ErrorMessage)))
                .Where(e => !string.IsNullOrWhiteSpace(e.Mensaje))
                .ToList();
            return errores.Count > 0 ? errores : new List<ErrorFormularioCxp> { new(string.Empty, "Datos inválidos.") };
        }
    }
}
