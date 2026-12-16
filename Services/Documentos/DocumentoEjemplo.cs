namespace TheBuryProject.Services.Documentos
{
    /// <summary>Contexto con datos de ejemplo para previsualizar plantillas sin una operación real.</summary>
    public static class DocumentoEjemplo
    {
        public static DocumentoContexto Construir(AnclaDocumento ancla)
        {
            var ctx = new DocumentoContexto { Ancla = ancla, ClaveAncla = "ejemplo:0" };

            foreach (var campo in CatalogoDocumento.ParaAncla(ancla))
            {
                ctx.Set(campo.Ruta, campo.Tipo switch
                {
                    TipoCampoDocumento.Numero => campo.Ruta.Contains("cantidad", StringComparison.OrdinalIgnoreCase) || campo.Ruta.EndsWith("numero", StringComparison.OrdinalIgnoreCase)
                        ? 6
                        : (object)12345.67m,
                    TipoCampoDocumento.Fecha => RelojComercial.Sistema.InicioDiaComercial,
                    TipoCampoDocumento.Booleano => true,
                    _ => campo.Valores?.FirstOrDefault() ?? $"[{campo.Etiqueta}]"
                });
            }

            ctx.Set("pago.importeEnLetras", NumeroALetras.Importe(12345.67m));
            // Etapa 2: el ejemplo es un crédito en pesos (las secciones {{#credito.enDolares}} no se muestran con datos de ejemplo).
            ctx.Set(DocumentoDolares.Marca, false);
            ctx.Set(DocumentoDolares.MarcaProvisoria, false);
            ctx.Set("documento.numero", "XXX-000000-000001");

            var productos = Enumerable.Range(1, 3).Select(i => DocumentoContextoBuilder.ItemProducto(
                $"P{i:000}", "Marca", $"Producto de ejemplo {i}", i, 1000m * i, 1000m * i * i)).ToList();
            DocumentoContextoBuilder.AplicarProductos(ctx, productos);

            var cuotas = Enumerable.Range(1, 6).Select(i => DocumentoContextoBuilder.ItemCuota(
                i, 5000m, 4000m, 1000m, RelojComercial.Sistema.InicioDiaComercial.AddMonths(i), "Pendiente")).ToList();
            DocumentoContextoBuilder.AplicarCuotas(ctx, cuotas);

            if (ancla == AnclaDocumento.Pago)
            {
                ctx.Colecciones["medios"] = new List<Dictionary<string, object?>>
                {
                    new(StringComparer.OrdinalIgnoreCase)
                    {
                        ["descripcion"] = "Efectivo", ["numeroCheque"] = "", ["banco"] = "", ["observaciones"] = "",
                        ["fechaVencimiento"] = "", ["importeFormato"] = FormatoArgentino.Importe(12345.67m)
                    }
                };
                ctx.Colecciones["imputaciones"] = new List<Dictionary<string, object?>>
                {
                    new(StringComparer.OrdinalIgnoreCase)
                    {
                        ["fecha"] = RelojComercial.Sistema.InicioDiaComercial, ["cuotaNumero"] = 5, ["cuotasTotal"] = 6,
                        ["operacionNumero"] = "VTA-000000", ["importeFormato"] = FormatoArgentino.Importe(12345.67m)
                    }
                };
            }

            return ctx;
        }
    }
}
