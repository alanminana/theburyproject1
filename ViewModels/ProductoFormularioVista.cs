namespace TheBuryProject.ViewModels
{
    /// <summary>
    /// Formulario único de producto (Views/Catalogo/_ProductoFormulario.cshtml), que se dibuja una vez para el alta y
    /// otra para la edición. Cada modo conserva sus ids de siempre, que usan producto-crear-modal.js,
    /// producto-editar-modal.js, producto-precio-calculo.js y las pruebas: un prefijo común no alcanza, porque el alta
    /// tiene dos familias (prod-create-* y modal-*). El envío (CreateAjax y EditAjax) no cambia.
    /// </summary>
    public sealed class ProductoFormularioVista
    {
        public bool EsAlta { get; init; }
        public required ProductoFormularioIds Ids { get; init; }

        /// <summary>Ids de categorías con «Control de serie por defecto» (JSON), para proponer el número de serie en el alta.</summary>
        public string CategoriasConControlSerie { get; init; } = "[]";

        public static ProductoFormularioVista ParaAlta(string categoriasConControlSerie) =>
            new() { EsAlta = true, Ids = ProductoFormularioIds.Alta, CategoriasConControlSerie = categoriasConControlSerie };

        public static ProductoFormularioVista ParaEdicion() =>
            new() { EsAlta = false, Ids = ProductoFormularioIds.Edicion };
    }

    /// <summary>Juego de ids de un modo del formulario de producto. Ver <see cref="ProductoFormularioVista"/>.</summary>
    public sealed record ProductoFormularioIds
    {
        public required string Dialogo { get; init; }
        public required string Titulo { get; init; }
        public required string Formulario { get; init; }
        public required string Resumen { get; init; }
        public required string ResumenTexto { get; init; }
        public required string Guardar { get; init; }
        public required string Codigo { get; init; }
        public required string Nombre { get; init; }
        public required string Descripcion { get; init; }
        public required string Categoria { get; init; }
        public required string Subcategoria { get; init; }
        public required string Marca { get; init; }
        public required string Submarca { get; init; }
        public required string CompraConIva { get; init; }
        public required string IvaCompra { get; init; }
        public required string CompraSinIva { get; init; }
        public required string IvaCompraImporte { get; init; }
        public required string Envio { get; init; }
        public required string Percepciones { get; init; }
        public required string OtrosCostos { get; init; }
        public required string CostoReal { get; init; }
        public required string CostoRealOculto { get; init; }
        public required string Ganancia { get; init; }
        public required string GananciaPesos { get; init; }
        public required string PrecioFinal { get; init; }
        public required string Alicuota { get; init; }
        public required string PorcentajeIva { get; init; }
        public required string VentaSinIva { get; init; }
        public required string IvaVenta { get; init; }
        public required string MaxCuotasSinInteres { get; init; }
        public required string CreditoMaxCuotas { get; init; }
        public required string CreditoCuotas { get; init; }
        public required string CaracteristicasCantidad { get; init; }
        public required string CaracteristicasCuerpo { get; init; }
        public required string CaracteristicaNombre { get; init; }
        public required string CaracteristicaValor { get; init; }
        public required string StockActual { get; init; }
        public required string StockMinimo { get; init; }
        public required string Activo { get; init; }

        public static readonly ProductoFormularioIds Alta = new()
        {
            Dialogo = "modal-nuevo-producto",
            Titulo = "modal-nuevo-producto-title",
            Formulario = "form-nuevo-producto",
            Resumen = "modal-validation-summary",
            ResumenTexto = "modal-validation-text",
            Guardar = "btn-guardar-producto",
            Codigo = "prod-create-Codigo",
            Nombre = "prod-create-Nombre",
            Descripcion = "prod-create-Descripcion",
            // En el alta la categoría y la marca se eligen con un buscador (ac-categoria y ac-marca) y viajan en estos ocultos.
            Categoria = "modal-categoriaId",
            Subcategoria = "modal-subcategoriaId",
            Marca = "modal-marcaId",
            Submarca = "modal-submarcaId",
            CompraConIva = "modal-precioCompra",
            IvaCompra = "modal-porcentajeIVACompra",
            CompraSinIva = "modal-precioCompraSinIva",
            IvaCompraImporte = "modal-ivaCompraImporte",
            Envio = "modal-costoEnvio",
            Percepciones = "modal-percepcionesCompra",
            OtrosCostos = "modal-otrosCostosCompra",
            CostoReal = "modal-costoRealFinal",
            CostoRealOculto = "modal-precioCompraRealFinal",
            Ganancia = "modal-margenPorcentaje",
            GananciaPesos = "modal-montoGanancia",
            PrecioFinal = "modal-precioFinal",
            Alicuota = "modal-alicuotaIVAId",
            PorcentajeIva = "modal-porcentajeIVA",
            VentaSinIva = "modal-ventaSinIva",
            IvaVenta = "modal-ivaVentaImporte",
            MaxCuotasSinInteres = "modal-maxCuotasSinInteres",
            CreditoMaxCuotas = "prod-create-CreditoPersonal-MaxCuotasCredito",
            CreditoCuotas = "modal-credito-cards",
            CaracteristicasCantidad = "modal-caracteristicas-count",
            CaracteristicasCuerpo = "modal-caracteristicas-body",
            CaracteristicaNombre = "modal-caract-nombre",
            CaracteristicaValor = "modal-caract-valor",
            StockActual = "prod-create-StockActual",
            StockMinimo = "prod-create-StockMinimo",
            Activo = "prod-create-activo"
        };

        public static readonly ProductoFormularioIds Edicion = new()
        {
            Dialogo = "modal-editar-producto",
            Titulo = "modal-editar-producto-title",
            Formulario = "form-editar-producto",
            Resumen = "prod-edit-validation-summary",
            ResumenTexto = "prod-edit-validation-text",
            Guardar = "btn-guardar-producto-edit",
            Codigo = "prod-edit-codigo",
            Nombre = "prod-edit-nombre",
            Descripcion = "prod-edit-descripcion",
            Categoria = "prod-edit-categoriaId",
            Subcategoria = "prod-edit-subcategoriaId",
            Marca = "prod-edit-marcaId",
            Submarca = "prod-edit-submarcaId",
            CompraConIva = "prod-edit-precioCompra",
            IvaCompra = "prod-edit-porcentajeIVACompra",
            CompraSinIva = "prod-edit-precioCompraSinIva",
            IvaCompraImporte = "prod-edit-ivaCompraImporte",
            Envio = "prod-edit-costoEnvio",
            Percepciones = "prod-edit-percepcionesCompra",
            OtrosCostos = "prod-edit-otrosCostosCompra",
            CostoReal = "prod-edit-costoRealFinal",
            CostoRealOculto = "prod-edit-precioCompraRealFinal",
            Ganancia = "prod-edit-margenPorcentaje",
            GananciaPesos = "prod-edit-montoGanancia",
            PrecioFinal = "prod-edit-precioFinal",
            Alicuota = "prod-edit-alicuotaIVAId",
            PorcentajeIva = "prod-edit-porcentajeIVA",
            VentaSinIva = "prod-edit-ventaSinIva",
            IvaVenta = "prod-edit-ivaVentaImporte",
            MaxCuotasSinInteres = "prod-edit-maxCuotasSinInteres",
            CreditoMaxCuotas = "prod-edit-credito-maxcuotas",
            CreditoCuotas = "prod-edit-credito-cards",
            CaracteristicasCantidad = "prod-edit-caracteristicas-count",
            CaracteristicasCuerpo = "prod-edit-caracteristicas-body",
            CaracteristicaNombre = "prod-edit-caract-nombre",
            CaracteristicaValor = "prod-edit-caract-valor",
            StockActual = "prod-edit-stockActual",
            StockMinimo = "prod-edit-stockMinimo",
            Activo = "prod-edit-activo"
        };
    }
}
