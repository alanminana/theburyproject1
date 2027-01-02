namespace TheBuryProject.Services.Moneda
{
    public enum EstadoLectorDeuda
    {
        /// <summary>Lee deuda y todavía NO sabe manejar créditos en dólares: hoy no los ve (filtro SoloPesosFijos). Bloquea la compuerta.</summary>
        PendienteUsd = 1,

        /// <summary>Maneja créditos en dólares de forma explícita (opt-in con <c>ConCreditosEnDolares</c> o <c>DeudaCreditoCalculador</c>).</summary>
        Adaptado = 2,

        /// <summary>Rechaza expresamente operar sobre créditos en dólares (con mensaje claro) hasta que haya criterio aprobado; tiene la barrera y su prueba.</summary>
        RechazaExpresamente = 5,

        /// <summary>Seguirá sin ver créditos en dólares a propósito (p. ej. el backfill histórico solo existe para créditos en pesos).</summary>
        SoloPesosPorDiseno = 3,

        /// <summary>El archivo coincide con la búsqueda por texto pero no lee deuda de créditos (cuotas de tarjeta, cuentas por pagar, mapeos).</summary>
        NoAplica = 4
    }

    public sealed record LectorDeDeuda(string Archivo, EstadoLectorDeuda Estado, string Etapa, string Nota);

    /// <summary>
    /// Inventario ejecutable de todo código que lee cuotas, cobros o saldos de crédito (fase 4, ver docs/dolarizacion/fase-4-consumidores.md).
    /// Una prueba de arquitectura exige que coincida con los archivos reales, y la compuerta de créditos en dólares permanece CERRADA
    /// mientras quede algún lector en <see cref="EstadoLectorDeuda.PendienteUsd"/>: no se puede otorgar ni cobrar un crédito en dólares
    /// que algún lector de deuda no sepa leer.
    /// </summary>
    public static class LectoresDeDeudaEnDolares
    {
        public static readonly IReadOnlyList<LectorDeDeuda> Todos =
        [
            // Cobros y operaciones (4.3)
            Ado("Services/CreditoService.cs", "4.4", "cobro, adelanto, estado, saldo, cancelación, detalle, cuotas vencidas, job de estado y listados (Index y panel por cliente) con el crédito en dólares y su equivalente aparte; el pago múltiple lo rechaza expresamente; el cobro exige identificar la operación; probado"),
            Ado("Services/CreditoService.Dolares.cs", "4.3", "circuito de cobranza en dólares (cotización, redondeo acumulativo, ledger, caja en pesos, saldo y estado del crédito); probado en OtorgamientoDolaresTests y CreditosDolaresSqlServerTests"),
            Ado("Controllers/CajaController.cs", "4.3", "el vínculo cobro-crédito-cliente de la conciliación ve los cobros de créditos en dólares (la caja sigue en pesos); probado"),
            Ado("Controllers/CreditoController.cs", "4.4", "cobro, adelanto, detalle, cuotas vencidas, comprobante, Index y panel por cliente en dólares (separados de los pesos); no lee deuda por su cuenta: usa el servicio y el servicio de consulta de UI; probado"),
            Ado("Controllers/VentaController.cs", "4.4", "ve el crédito en dólares de la venta (confirmar, banner de primera cuota, borrador); EditAjax rechaza antes de guardar con la compuerta cerrada; el aviso de la primera cuota que vence hoy distingue pesos y dólares; probado"),
            Ado("Services/VentaService.cs", "4.5", "otorgamiento (permiso, habilitación global y por plan, compuerta, cotización aceptada, cuotas en USD, anticipo en pesos), consultas de la venta y cupo propio; cancelación con las mismas restricciones que en pesos (C-11 revisada en 4.3: un crédito otorgado sin cobros se cancela; con cobros, anticipo o devoluciones se rechaza); probado"),
            Ado("Services/CreditoSimulacionVentaService.cs", "4.2", "simulación en USD tras la compuerta, una conversión, sin gastos (C-02); probada"),
            Ado("Services/PlanCuotasProyector.cs", "4.2", "plan persistido y proyectado en USD con Moneda explícita; probado"),
            Ado("Helpers/AutoMapperProfile.cs", "4.2", "ViewModels con modalidad y dólares; el formulario nunca los escribe; probado"),
            new("Helpers/VentaViewBagBuilder.cs", EstadoLectorDeuda.SoloPesosPorDiseno, "4.2", "lista los créditos de pesos del cliente que se pueden aplicar a una venta; un crédito en dólares nace de la venta en el asistente de crédito, nunca se elige acá"),

            // Mora, punitorios, cupo, reportes (4.4)
            Ado("Services/MoraService.cs", "4.4", "proceso de mora, alertas, prioridades, ficha, bandeja y KPIs con deuda en dólares: la mora se decide por días y saldo en dólares y el equivalente solo compara umbrales (C-08); los acuerdos siguen rechazados (C-09); probado"),
            Ado("Services/Moneda/DiferenciasCambioService.cs", "4.7", "reporte de diferencias de cambio (C-13 B): solo lee lo registrado en cada cobro en dólares; vincula comprobantes a mano, sin emitir ni recalcular; probado"),
            Ado("Services/PunitorioService.cs", "4.7", "mismo motor en las dos monedas: en dólares usa sus propias configuraciones (sin tasa predeterminada), el saldo vencido y los cobros en US$, las mismas reglas de gracia; aplica y anula con la compuerta (laboratorio); probado"),
            Ado("Services/CreditoDisponibleService.cs", "4.4", "cupo: saldo en dólares a la cotización del día (C-10); pruebas en CreditosDolaresLectoresTests"),
            Ado("Services/ValidacionVentaService.cs", "4.4", "saldo propio y cupo contra un crédito específico en pesos equivalentes (C-10); probado"),
            Ado("Services/ClienteAptitudService.cs", "4.4", "mora en dólares con su equivalente para los umbrales monetarios y crédito utilizado al dólar de hoy (C-08, C-10); probado"),
            Ado("Services/ClienteScoringService.cs", "4.4", "el scoring ve los créditos en dólares del cliente; probado"),
            Ado("Services/ClienteScoringCalculator.cs", "4.4", "atraso de una cuota en dólares por días y saldo en dólares, nunca por pesos; probado"),
            Ado("Services/ClienteService.cs", "4.4", "baja protegida con créditos y cuotas en dólares; listado y ficha cuentan los créditos en dólares y separan MontoAdeudado (pesos) de MontoAdeudadoUsd (C-14); probado"),
            Ado("Services/DashboardService.cs", "4.4", "KPIs, efectividad de cobranza, cobranza mensual y créditos por estado con pesos fijos, dólares y equivalente separados; lo cobrado son los pesos efectivamente cobrados, sin revaluar (C-14); probado"),
            Ado("Services/ReporteService.cs", "4.4", "morosidad: deuda en dólares con su equivalente y aparte (C-14); probado"),
            Ado("Services/CreditoUiQueryService.cs", "4.3", "agrupación por cliente: saldo y mora en dólares aparte de los pesos (C-14); probado"),

            // Documentos (4.5)
            Ado("Services/ContratoVentaCreditoService.cs", "E2", "etapa 2 (C-12): con el criterio abierto (laboratorio o resuelto) emite el contrato y el pagaré de un crédito en dólares por el motor documental (plan en USD con gastos, igual al que se persiste); sus lecturas de contratos incluyen los de dólares (existe, ver, por crédito); con C-12 cerrado, el rechazo explícito; probado"),
            Ado("Services/Documentos/DocumentoContextoBuilder.cs", "E2", "etapa 2: con C-12 abierto arma el contexto real en dólares (capital, total en números y letras, plan en USD, cotización y fecha de origen, equivalente informativo, cobros) con leyenda provisoria mientras C-12 no esté resuelto; cerrado, rechaza; vista previa de prueba aparte; probado"),
            Ado("Services/Documentos/DocumentoService.cs", "E2", "etapa 2: con C-12 cerrado no emite (no emitido, nunca obligatorio); abierto, emite solo plantillas con sección {{#credito.enDolares}} o que no tratan la deuda, con leyenda provisoria; probado"),
            Ado("Services/VentaNumberGenerator.cs", "E2", "no renumera una venta con contrato emitido, también si su crédito es en dólares"),
            Ado("Services/DescuentoVisibilidadService.cs", "E2", "el contrato emitido con descuentos también restringe la vista cuando su crédito es en dólares"),
            Ado("Services/Documentos/DocumentoConfiguracionService.cs", "4.5", "vista previa: una operación de crédito en dólares solo se previsualiza como DOCUMENTO DE PRUEBA en el laboratorio (nunca emitible); fuera de él se rechaza con el motivo C-12; probado"),

            Ado("Services/DevolucionService.cs", "etapa 2", "E-05: bloquea la devolución de una venta con crédito personal vigente también cuando el crédito está en dólares; solo lee el estado del crédito con ConCreditosEnDolares; probado"),

            Ado("Services/Moneda/CajaDolares.cs", "4.8", "recepción de dólares billete por el cobro de una cuota: lee solo el cobro registrado (pesos cobrados, cotización y movimiento de caja) con ConCreditosEnDolares; no recalcula deuda; probado"),

            new("Services/PagoCuotaBackfillService.cs", EstadoLectorDeuda.SoloPesosPorDiseno, "-", "reconstruye el ledger histórico: solo existe para créditos en pesos"),

            // E-06 (etapa 2): leen el crédito navegando desde la venta o la cuota (la búsqueda por texto no los veía).
            Ado("Services/MovimientoStockReferenciaResolver.cs", "E2", "la referencia de un movimiento de stock muestra la cantidad de cuotas también de una venta con crédito en dólares; solo lee CantidadCuotas, no deuda"),
            Ado("Services/Moneda/SaldoCuotaDolares.cs", "4.4", "criterio de cuota con saldo en la moneda del crédito (pesos o dólares); lo aplica quien ya hizo el opt-in"),
            Ado("Services/BorradorCreditoVencimientoService.cs", "CRE-UX-01",
                "vencimiento de ventas a crédito sin confirmar: la población (ConCreditosEnDolares) incluye los créditos en dólares sin confirmar que reservan cupo (saldo en dólares mayor que cero) y sus cuotas y contratos dados de baja (ConEliminadosYCreditosEnDolares); solo lee estado, saldo y existencia de operaciones, no calcula deuda; la cancelación pasa por la misma compuerta «anular» que la baja manual; probado"),

            // Coinciden con la búsqueda por texto pero no leen deuda de créditos
            Na("Data/AppDbContext.cs", "mapeo y barreras del modelo"),
            Na("Data/CreditosDolaresSaveGuard.cs", "barrera de guardado: consulta la moneda del crédito padre para validar, no lee deuda"),
            Na("Data/CreditosDolaresModelConfiguration.cs", "define el filtro SoloPesosFijos y el opt-in; no lee datos"),
            Na("Services/Documentos/DocumentoConfiguracionCredito.cs", "cuenta contratos emitidos (numeración), no lee deuda"),
            Na("Services/Documentos/DocumentoSeeder.cs", "cuenta contratos emitidos (numeración), no lee deuda"),
            Na("Controllers/ConfiguracionPagoController.cs", "cuotas de tarjeta y recargos"),
            Na("Controllers/ProductoController.cs", "configuración de crédito personal por producto"),
            Na("Controllers/CuentaPorPagarController.cs", "cuentas por pagar a proveedores"),
            Na("Services/CuentaPorPagarService.cs", "cuentas por pagar a proveedores"),
            Na("Services/CuentaPorPagarService.CuentaCorriente.cs", "cuenta corriente, pago y adelanto de un proveedor (tanda 7 de Proveedores)"),
            Na("Services/OrdenCompraService.cs", "saldo de los comprobantes del proveedor de una orden de compra (tanda 4 de Proveedores)"),
            Na("Helpers/CuentaPorPagarUiHelper.cs", "sugerencia del pago a proveedores: saldo de sus facturas, no de créditos"),
            Na("Services/ProveedorService.cs", "saldo de proveedores"),
            Na("Services/ProductoCreditoPersonalConfigService.cs", "configuración, no deuda"),
            Na("Services/Interfaces/IFinancialCalculationService.cs", "contrato de cálculo puro"),
        ];

        public static int Pendientes => Todos.Count(l => l.Estado == EstadoLectorDeuda.PendienteUsd);

        private static LectorDeDeuda Ado(string archivo, string etapa, string nota) =>
            new(archivo, EstadoLectorDeuda.Adaptado, etapa, nota);

        private static LectorDeDeuda Rec(string archivo, string etapa, string nota) =>
            new(archivo, EstadoLectorDeuda.RechazaExpresamente, etapa, nota);

        private static LectorDeDeuda Pend(string archivo, string etapa, string nota) =>
            new(archivo, EstadoLectorDeuda.PendienteUsd, etapa, nota);

        private static LectorDeDeuda Na(string archivo, string nota) =>
            new(archivo, EstadoLectorDeuda.NoAplica, "-", nota);
    }
}
