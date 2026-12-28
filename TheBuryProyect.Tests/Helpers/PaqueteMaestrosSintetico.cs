using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using TheBuryProject.Helpers;

namespace TheBuryProject.Tests.Helpers;

/// <summary>
/// Paquete de importación de maestros con datos sintéticos (nunca datos reales), con el mismo contrato que el paquete
/// generado: CSV con BOM y «;», manifest.json y checksums.sha256. Se escribe en una carpeta temporal propia.
/// </summary>
public sealed class PaqueteMaestrosSintetico : IDisposable
{
    public string Directorio { get; } = Path.Combine(Path.GetTempPath(), "paquete-sintetico-" + Guid.NewGuid().ToString("N"));

    public List<Dictionary<string, string>> Categorias { get; } = new();
    public List<Dictionary<string, string>> Subcategorias { get; } = new();
    public List<Dictionary<string, string>> Marcas { get; } = new();
    public List<Dictionary<string, string>> Proveedores { get; } = new();
    public List<Dictionary<string, string>> Productos { get; } = new();
    public List<Dictionary<string, string>> Caracteristicas { get; } = new();
    public List<Dictionary<string, string>> Clientes { get; } = new();
    public List<Dictionary<string, string>> Esperadas { get; } = new();

    private static readonly string[] ColCategorias = { "clave_origen", "hash_origen", "hash_normalizado", "codigo_erp", "nombre", "descripcion", "activo", "motivos_estado", "origen_NOMBRE" };
    private static readonly string[] ColSubcategorias = { "clave_origen", "hash_origen", "hash_normalizado", "codigo_erp", "categoria_clave_origen", "categoria_codigo_erp", "nombre", "descripcion", "activo", "motivos_estado" };
    private static readonly string[] ColMarcas = { "clave_origen", "hash_origen", "hash_normalizado", "codigo_erp", "reutiliza_sembrada", "nombre", "descripcion", "pais_origen", "activo", "motivos_estado" };
    private static readonly string[] ColProveedores = { "clave_origen", "hash_origen", "hash_normalizado", "cuit", "cuit_provisional", "razon_social", "nombre_fantasia", "email", "telefono", "telefono_provisional", "direccion", "ciudad", "provincia", "codigo_postal", "contacto", "activo", "motivos_estado" };
    private static readonly string[] ColProductos = { "clave_origen", "hash_origen", "hash_normalizado", "codigo_erp", "nombre", "descripcion", "categoria_clave_origen", "categoria_codigo_erp", "subcategoria_clave_origen", "subcategoria_codigo_erp", "marca_clave_origen", "marca_codigo_erp", "costo_compra_con_iva", "costo_pendiente", "precio_venta", "alicuota_iva_codigo", "stock_minimo", "unidad_medida", "requiere_numero_serie", "activo", "motivos_estado", "origen_PREC05", "origen_PRE205" };
    private static readonly string[] ColCaracteristicas = { "producto_clave_origen", "nombre", "valor" };
    private static readonly string[] ColClientes = { "clave_origen", "hash_origen", "hash_normalizado", "tipo_documento", "numero_documento", "cuil_cuit", "apellido", "nombre", "telefono", "telefono_provisional", "telefono_alternativo", "telefono_alternativo_provisional", "email", "domicilio", "domicilio_provisional", "localidad", "provincia", "codigo_postal", "condicion_iva", "activo", "motivos_estado" };
    private static readonly string[] ColEsperadas = { "entidad", "clave_origen", "regla", "campo", "detalle" };

    /// <summary>Catálogo mínimo y coherente: 1 rubro con 1 subrubro, 2 marcas (una sembrada), 2 proveedores, 2 productos y 2 clientes.</summary>
    public static PaqueteMaestrosSintetico Basico()
    {
        var p = new PaqueteMaestrosSintetico();
        p.Categorias.Add(Fila(("clave_origen", "SINT_CAT:01"), ("codigo_erp", "CAT0001"), ("nombre", "RUBRO SINTETICO"), ("activo", "SI"), ("origen_NOMBRE", "RUBRO SINTETICO")));
        p.Subcategorias.Add(Fila(("clave_origen", "SINT_SUB:01-01"), ("codigo_erp", "CAT0002"), ("categoria_clave_origen", "SINT_CAT:01"),
            ("categoria_codigo_erp", "CAT0001"), ("nombre", "SUBRUBRO SINTETICO"), ("activo", "SI")));
        p.Marcas.Add(Fila(("clave_origen", "SINT_MAR:01"), ("codigo_erp", "MAR0001"), ("reutiliza_sembrada", "NO"), ("nombre", "MARCA SINTETICA"), ("activo", "SI")));
        p.Marcas.Add(Fila(("clave_origen", "SINT_MAR:02"), ("codigo_erp", "SAM"), ("reutiliza_sembrada", "SI"), ("nombre", "SAMSUNG"), ("activo", "SI")));
        p.Proveedores.Add(Fila(("clave_origen", "SINT_PRV:01"), ("cuit", "00000000000"), ("cuit_provisional", "SI"), ("razon_social", "PROVEEDOR SINTETICO UNO"),
            ("telefono", "02226 400001"), ("telefono_provisional", "NO"), ("activo", "SI")));
        p.Proveedores.Add(Fila(("clave_origen", "SINT_PRV:02"), ("cuit", "00000000000"), ("cuit_provisional", "SI"), ("razon_social", "PROVEEDOR SINTETICO DOS"),
            ("telefono_provisional", "NO"), ("activo", "NO"), ("motivos_estado", "PRV_SIN_COMPRAS_24M")));
        p.Productos.Add(Fila(("clave_origen", "SINT_ART:0001"), ("codigo_erp", "PRD000001"), ("nombre", "PRODUCTO SINTETICO UNO"),
            ("categoria_clave_origen", "SINT_CAT:01"), ("categoria_codigo_erp", "CAT0001"), ("subcategoria_clave_origen", "SINT_SUB:01-01"), ("subcategoria_codigo_erp", "CAT0002"),
            ("marca_clave_origen", "SINT_MAR:01"), ("marca_codigo_erp", "MAR0001"), ("costo_compra_con_iva", "0.00"), ("costo_pendiente", "SI"),
            ("precio_venta", "15000.00"), ("alicuota_iva_codigo", "IVA_21"), ("stock_minimo", "0"), ("unidad_medida", "UN"), ("requiere_numero_serie", "NO"),
            ("activo", "SI"), ("origen_PREC05", "9000.00"), ("origen_PRE205", "15000.00")));
        p.Productos.Add(Fila(("clave_origen", "SINT_ART:0002"), ("codigo_erp", "PRD000002"), ("nombre", "PRODUCTO SINTETICO DOS"),
            ("categoria_clave_origen", "SINT_CAT:01"), ("categoria_codigo_erp", "CAT0001"),
            ("marca_clave_origen", "SINT_MAR:02"), ("marca_codigo_erp", "SAM"), ("costo_compra_con_iva", "0.00"), ("costo_pendiente", "SI"),
            ("precio_venta", "800.00"), ("alicuota_iva_codigo", "IVA_10_5"), ("stock_minimo", "0"), ("unidad_medida", "UN"), ("requiere_numero_serie", "NO"),
            ("activo", "NO"), ("motivos_estado", "PRD_DISCONTINUADO_B|PRD_PRECIO_DESACTUALIZADO"), ("origen_PREC05", "500.00"), ("origen_PRE205", "800.00")));
        p.Caracteristicas.Add(Fila(("producto_clave_origen", "SINT_ART:0001"), ("nombre", "Código de barras"), ("valor", "7790001000019")));
        p.Clientes.Add(Fila(("clave_origen", "SINT_CLI:0001"), ("tipo_documento", "DNI"), ("numero_documento", "30111222"), ("apellido", "SINTETICO"), ("nombre", "UNO"),
            ("telefono", "02226 401234"), ("telefono_provisional", "NO"), ("telefono_alternativo_provisional", "NO"),
            ("domicilio", "SIN DOMICILIO"), ("domicilio_provisional", "SI"), ("localidad", "CIUDAD SINTETICA"), ("provincia", "Buenos Aires"),
            ("condicion_iva", "CONSUMIDOR_FINAL"), ("activo", "SI")));
        p.Clientes.Add(Fila(("clave_origen", "SINT_CLI:0002"), ("tipo_documento", "LE"), ("numero_documento", "4555666"), ("apellido", "SINTETICO"), ("nombre", "DOS"),
            ("telefono", "000 123456"), ("telefono_provisional", "SI"), ("telefono_alternativo_provisional", "NO"),
            ("domicilio", "CALLE FALSA 123"), ("domicilio_provisional", "NO"), ("localidad", "CIUDAD SINTETICA"),
            ("condicion_iva", "PENDIENTE_DETERMINAR"), ("activo", "NO"), ("motivos_estado", "CLI_SIN_VENTAS_DESDE_2022")));

        p.Esperadas.Add(Fila(("entidad", "Cliente"), ("clave_origen", "SINT_CLI:0001"), ("regla", "CLI-DOM-PROVISIONAL"), ("campo", "domicilio")));
        p.Esperadas.Add(Fila(("entidad", "Cliente"), ("clave_origen", "SINT_CLI:0002"), ("regla", "CLI-IVA-PENDIENTE"), ("campo", "condicion_iva")));
        p.Esperadas.Add(Fila(("entidad", "Producto"), ("clave_origen", "SINT_ART:0002"), ("regla", "PRD-SUBCAT-FALTANTE"), ("campo", "subcategoria")));
        p.Esperadas.Add(Fila(("entidad", "Producto"), ("clave_origen", "SINT_ART:0002"), ("regla", "PRD-PRECIO-DESACTUALIZADO"), ("campo", "precio_venta")));
        p.Esperadas.Add(Fila(("entidad", "Cliente"), ("clave_origen", "SINT_CLI:0002"), ("regla", "CLI-TEL-AREA-PROVISIONAL"), ("campo", "telefono")));
        // El paquete trae el área dentro del número («02226 401234»): el ERP la guarda así y Calidad de datos pide separarla
        // (sin área aparte, con un espacio y con 11 números en el campo del número). Nada se deduce al importar.
        foreach (var regla in new[] { "CLI-TEL-AREA-FALTANTE", "CLI-TEL-SEPARADORES", "CLI-TEL-LONGITUD" })
            p.Esperadas.Add(Fila(("entidad", "Cliente"), ("clave_origen", "SINT_CLI:0001"), ("regla", regla), ("campo", "telefono")));
        foreach (var prv in new[] { "SINT_PRV:01", "SINT_PRV:02" })
        {
            p.Esperadas.Add(Fila(("entidad", "Proveedor"), ("clave_origen", prv), ("regla", "PRV-CUIT-PROVISIONAL"), ("campo", "cuit")));
            p.Esperadas.Add(Fila(("entidad", "Proveedor"), ("clave_origen", prv), ("regla", "PRV-DIR-FALTANTE"), ("campo", "direccion")));
        }
        foreach (var art in new[] { "SINT_ART:0001", "SINT_ART:0002" })
            p.Esperadas.Add(Fila(("entidad", "Producto"), ("clave_origen", art), ("regla", "PRD-COSTO-PENDIENTE"), ("campo", "costo_compra_con_iva")));
        return p;
    }

    public static Dictionary<string, string> Fila(params (string Columna, string Valor)[] valores) =>
        valores.ToDictionary(v => v.Columna, v => v.Valor, StringComparer.Ordinal);

    /// <summary>Escribe el paquete (recalcula hashes de fila, checksums y manifiesto) y devuelve su carpeta.</summary>
    public string Escribir()
    {
        Directory.CreateDirectory(Path.Combine(Directorio, "normalizados"));
        Directory.CreateDirectory(Path.Combine(Directorio, "inconsistencias"));
        var archivos = new List<string>();
        void Csv(string relativa, string[] columnas, List<Dictionary<string, string>> filas, bool conHash)
        {
            var sb = new StringBuilder();
            sb.Append(string.Join(';', columnas)).Append("\r\n");
            foreach (var f in filas)
            {
                if (conHash)
                {
                    var contenido = string.Join("|", columnas.Where(c => c is not ("hash_origen" or "hash_normalizado")).Select(c => f.GetValueOrDefault(c, "")));
                    f["hash_origen"] = Sha(contenido);
                    f["hash_normalizado"] = Sha("n|" + contenido);
                }
                // Como el generador: el paquete es de máquina a máquina, sin neutralizar fórmulas (no se abre en Excel).
                sb.Append(string.Join(';', columnas.Select(c => "\"" + f.GetValueOrDefault(c, "").Replace("\"", "\"\"") + "\""))).Append("\r\n");
            }
            File.WriteAllBytes(Path.Combine(Directorio, relativa), CsvErp.ConBom(sb.ToString()));
            archivos.Add(relativa.Replace('\\', '/'));
        }

        Csv("normalizados/categorias.csv", ColCategorias, Categorias, true);
        Csv("normalizados/subcategorias.csv", ColSubcategorias, Subcategorias, true);
        Csv("normalizados/marcas.csv", ColMarcas, Marcas, true);
        Csv("normalizados/proveedores.csv", ColProveedores, Proveedores, true);
        Csv("normalizados/productos.csv", ColProductos, Productos, true);
        Csv("normalizados/productos_caracteristicas.csv", ColCaracteristicas, Caracteristicas, false);
        Csv("normalizados/clientes.csv", ColClientes, Clientes, true);
        Csv("inconsistencias/esperadas.csv", ColEsperadas, Esperadas, false);

        var lineas = archivos.Order(StringComparer.Ordinal).Select(a => $"{a}\t{ShaArchivo(a)}\n");
        var manifiesto = new
        {
            formato = "paquete-importacion-maestros",
            version_esquema = "1.0.0",
            origen = new { sistema = "SINTETICO" },
            fecha_corte = "2026-12-23",
            hash_funcional = Sha(string.Concat(lineas)),
        };
        File.WriteAllText(Path.Combine(Directorio, "manifest.json"), JsonSerializer.Serialize(manifiesto), new UTF8Encoding(false));
        archivos.Add("manifest.json");

        File.WriteAllText(Path.Combine(Directorio, "checksums.sha256"),
            string.Concat(archivos.Select(a => $"{ShaArchivo(a)}  {a}\n")), new UTF8Encoding(false));
        return Directorio;
    }

    public string HashManifiesto() => ShaArchivo("manifest.json");

    private string ShaArchivo(string relativa) =>
        Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(Path.Combine(Directorio, relativa))));

    private static string Sha(string texto) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(texto)));

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(Directorio))
                Directory.Delete(Directorio, recursive: true);
        }
        catch (IOException)
        {
            // Carpeta temporal: si quedó tomada, la limpia el sistema.
        }
    }
}
