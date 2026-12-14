using System.Diagnostics;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using TheBuryProject.Data;
using TheBuryProject.Tests.E2ESeeding;
using Xunit.Abstractions;

namespace TheBuryProject.Tests.Esquema;

/// <summary>Base recién migrada y descartable (TbpIdq_C_*) en el SQL Server de QA_ESQUEMA_SQL: se crea al empezar y se borra al terminar.</summary>
public sealed class BaseEsquemaFixture : IAsyncLifetime
{
    public const string Variable = "QA_ESQUEMA_SQL";
    private static string? Administracion => Environment.GetEnvironmentVariable(Variable);

    public string Base { get; } = "TbpIdq_C_" + Guid.NewGuid().ToString("N")[..8];
    public TimeSpan Migracion { get; private set; }

    public async Task InitializeAsync()
    {
        if (string.IsNullOrWhiteSpace(Administracion)) return;
        Migracion = await CrearMigradaAsync(Base, intercalacion: null);
    }

    public Task DisposeAsync() => string.IsNullOrWhiteSpace(Administracion) ? Task.CompletedTask : BorrarAsync(Base);

    public static string Cadena(string catalogo)
    {
        var csb = new SqlConnectionStringBuilder(Administracion);
        // Estas pruebas hacen DDL: solo se admite un servidor en loopback y con puerto explícito, nunca una LocalDB ni la base del ERP.
        if (!System.Text.RegularExpressions.Regex.IsMatch(csb.DataSource, @"^(127\.0\.0\.1|localhost),\d+$"))
            throw new InvalidOperationException($"{Variable} tiene que apuntar a un SQL Server descartable en loopback con puerto explícito.");
        csb.InitialCatalog = catalogo;
        csb.Pooling = false;
        return csb.ConnectionString;
    }

    /// <param name="hasta">Última migración a aplicar; sin ella se aplican todas.</param>
    public static async Task<TimeSpan> CrearMigradaAsync(string nombre, string? intercalacion, string? hasta = null)
    {
        await EjecutarAsync("master", $"CREATE DATABASE [{nombre}]{(intercalacion == null ? "" : $" COLLATE {intercalacion}")};");
        var reloj = Stopwatch.StartNew();
        await using var context = Contexto(nombre);
        context.Database.SetCommandTimeout(300);
        await context.GetService<IMigrator>().MigrateAsync(hasta);
        return reloj.Elapsed;
    }

    public static AppDbContext Contexto(string nombre) => new(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(Cadena(nombre)).Options);

    public static Task BorrarAsync(string nombre) => EjecutarAsync("master",
        $"IF DB_ID(N'{nombre}') IS NOT NULL BEGIN ALTER DATABASE [{nombre}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{nombre}]; END;");

    public static async Task EjecutarAsync(string catalogo, string sql)
    {
        await using var c = new SqlConnection(Cadena(catalogo));
        await c.OpenAsync();
        await EjecutarAsync(c, null, sql);
    }

    public static async Task EjecutarAsync(SqlConnection c, SqlTransaction? t, string sql)
    {
        // Un lote por línea «GO»: CREATE VIEW y CREATE TRIGGER exigen ser los primeros del suyo.
        foreach (var lote in sql.Split("\nGO\n", StringSplitOptions.RemoveEmptyEntries))
        {
            await using var cmd = new SqlCommand(lote, c, t) { CommandTimeout = 300 };
            await cmd.ExecuteNonQueryAsync();
        }
    }

    /// <summary>Ejecuta la MISMA consulta que usa quien exporta a mano y devuelve sus filas.</summary>
    public static async Task<List<string>> ExportarAsync(SqlConnection c, SqlTransaction? t = null)
    {
        var filas = new List<string>();
        await using var cmd = new SqlCommand(await File.ReadAllTextAsync(ComparadorEsquemaTests.Archivo("exportar-esquema.sql")), c, t);
        await using var r = await cmd.ExecuteReaderAsync();
        do while (await r.ReadAsync()) filas.Add(r.GetString(0)); while (await r.NextResultAsync());
        return filas;
    }
}

/// <summary>
/// Comparador de esquema contra SQL Server real. NO corre por defecto: exige QA_ESQUEMA_SQL (administrador de un SQL Server DESCARTABLE en
/// loopback). Cada divergencia se provoca dentro de una transacción que siempre se deshace.
/// </summary>
public class EsquemaSqlServerTests(BaseEsquemaFixture fixture, ITestOutputHelper salida) : IClassFixture<BaseEsquemaFixture>
{
    private static readonly Lazy<EsquemaComparable> Modelo = new(() =>
    {
        using var context = BaseEsquemaFixture.Contexto("TbpIdq_C_modelo");
        return EsquemaComparable.DesdeModelo(context);
    });
    private static readonly Lazy<LineaBase> Conocidas = new(() => LineaBase.Leer(ComparadorEsquemaTests.Archivo("linea-base.json")));

    private async Task<SqlConnection> AbrirAsync(string? cadena = null)
    {
        var c = new SqlConnection(cadena ?? BaseEsquemaFixture.Cadena(fixture.Base));
        await c.OpenAsync();
        return c;
    }

    private static async Task<ResultadoComparacion> CompararAsync(SqlConnection c, SqlTransaction? t = null) =>
        ComparadorEsquema.Comparar(Modelo.Value, EsquemaComparable.DesdeCatalogo(await BaseEsquemaFixture.ExportarAsync(c, t), c.Database), Conocidas.Value);

    private static void SinNovedades(ResultadoComparacion r) => Assert.True(r.Nuevas.Count == 0 && r.Resueltas.Count == 0, r.Informe());

    [RequiresEnvVarFact(BaseEsquemaFixture.Variable)]
    public async Task BaseRecienMigrada_SinNovedades_YTiempos()
    {
        var reloj = Stopwatch.StartNew();
        _ = Modelo.Value;
        var modelo = reloj.Elapsed;

        await using var c = await AbrirAsync();
        var lecturas = new List<double>();
        List<string> filas = [];
        for (var i = 0; i < 5; i++)
        {
            reloj.Restart();
            filas = await BaseEsquemaFixture.ExportarAsync(c);
            lecturas.Add(reloj.Elapsed.TotalMilliseconds);
        }
        reloj.Restart();
        var r = ComparadorEsquema.Comparar(Modelo.Value, EsquemaComparable.DesdeCatalogo(filas, fixture.Base), Conocidas.Value);
        var comparacion = reloj.Elapsed;

        salida.WriteLine($"migrar {fixture.Migracion.TotalSeconds:n1} s | modelo {modelo.TotalMilliseconds:n0} ms | leer catálogo {string.Join(" / ", lecturas.Select(x => x.ToString("n0")))} ms"
            + $" | comparar {comparacion.TotalMilliseconds:n0} ms | {filas.Count} filas, {filas.Sum(f => System.Text.Encoding.UTF8.GetByteCount(f)) / 1024.0:n0} KB, la mayor {filas.Max(f => f.Length)} caracteres");
        salida.WriteLine($"objetos comparados: {string.Join(", ", Modelo.Value.Objetos.GroupBy(o => o.Clase).Select(g => $"{g.Key} {g.Count()}"))}; migraciones {Modelo.Value.Migraciones.Count}");
        salida.WriteLine(r.Informe());
        SinNovedades(r);
        Assert.NotEmpty(r.Conocidas);
    }

    private const string QuitarDefault = """
        DECLARE @n sysname = (SELECT d.name FROM sys.default_constraints d JOIN sys.columns c ON c.default_object_id = d.object_id
                              WHERE d.parent_object_id = OBJECT_ID(N'Productos') AND c.name = N'CostoEnvio');
        EXEC(N'ALTER TABLE Productos DROP CONSTRAINT [' + @n + N']');
        """;

    /// <summary>Divergencia, DDL que la provoca, y la ÚNICA diferencia que tiene que aparecer (clase, objeto, propiedad, valor en la base).</summary>
    private static readonly (string Caso, string Sql, string Clase, string Objeto, string Propiedad, string Fisico)[] Divergencias =
    [
        ("tabla de más", "CREATE TABLE QaExtra (Id int NOT NULL CONSTRAINT PK_QaExtra PRIMARY KEY, Dato nvarchar(10) NULL);", "TABLA", "QaExtra", "objeto", "existe"),
        ("tabla de más en otro esquema", "CREATE SCHEMA qa\nGO\nCREATE TABLE qa.Marcas (Id int NOT NULL);", "TABLA", "qa.Marcas", "objeto", "existe"),
        ("tabla de menos", "DROP TABLE LogsMora;", "TABLA", "LogsMora", "objeto", "no existe"),
        ("columna de más", "ALTER TABLE Marcas ADD QaExtra int NULL;", "COLUMNA", "Marcas.QaExtra", "objeto", "*"),
        ("columna de menos", "ALTER TABLE Garantes DROP COLUMN Relacion;", "COLUMNA", "Garantes.Relacion", "objeto", "no existe"),
        ("tipo", "ALTER TABLE LogsMora ALTER COLUMN CuotasProcesadas bigint NOT NULL;", "COLUMNA", "LogsMora.CuotasProcesadas", "tipo", "bigint"),
        ("largo", "ALTER TABLE Garantes ALTER COLUMN Domicilio nvarchar(100) NULL;", "COLUMNA", "Garantes.Domicilio", "tipo", "nvarchar(100)"),
        ("largo máximo", "ALTER TABLE LogsMora ALTER COLUMN Mensaje nvarchar(500) NULL;", "COLUMNA", "LogsMora.Mensaje", "tipo", "nvarchar(500)"),
        ("precisión y escala", "ALTER TABLE LogsMora ALTER COLUMN TotalMora decimal(18,4) NOT NULL;", "COLUMNA", "LogsMora.TotalMora", "tipo", "decimal(18,4)"),
        ("nulabilidad más estricta", "ALTER TABLE Garantes ALTER COLUMN Telefono nvarchar(20) NOT NULL;", "COLUMNA", "Garantes.Telefono", "nulabilidad", "NOT NULL"),
        ("nulabilidad más laxa", "ALTER TABLE LogsMora ALTER COLUMN Errores int NULL;", "COLUMNA", "LogsMora.Errores", "nulabilidad", "NULL"),
        ("colación", "ALTER TABLE Garantes ALTER COLUMN Nombre nvarchar(100) COLLATE Latin1_General_BIN2 NULL;", "COLUMNA", "Garantes.Nombre", "colación", "Latin1_General_BIN2"),
        ("columna que pasó a calculada", "ALTER TABLE Garantes DROP COLUMN Relacion;\nGO\nALTER TABLE Garantes ADD Relacion AS (Nombre + N' x') PERSISTED;", "COLUMNA", "Garantes.Relacion", "cálculo", "[nombre]+N' x' PERSISTED"),
        ("DEFAULT 0 donde no había", "ALTER TABLE LogsMora ADD DEFAULT 0 FOR Errores;", "COLUMNA", "LogsMora.Errores", "DEFAULT", "0"),
        ("DEFAULT quitado", QuitarDefault, "COLUMNA", "Productos.CostoEnvio", "DEFAULT", EsquemaComparable.SinDefault),
        ("DEFAULT distinto", QuitarDefault + "\nALTER TABLE Productos ADD DEFAULT 1.5 FOR CostoEnvio;", "COLUMNA", "Productos.CostoEnvio", "DEFAULT", "1.5"),
        ("CHECK quitado", "ALTER TABLE PuntajeCreditoLimites DROP CONSTRAINT CK_PuntajeCreditoLimites_Puntaje;", "CHECK", "PuntajeCreditoLimites.CK_PuntajeCreditoLimites_Puntaje", "objeto", "no existe"),
        ("CHECK con otra expresión", "ALTER TABLE PuntajeCreditoLimites DROP CONSTRAINT CK_PuntajeCreditoLimites_Puntaje; ALTER TABLE PuntajeCreditoLimites ADD CONSTRAINT CK_PuntajeCreditoLimites_Puntaje CHECK (Puntaje BETWEEN 0 AND 6);", "CHECK", "PuntajeCreditoLimites.CK_PuntajeCreditoLimites_Puntaje", "expresión", "[puntaje]<=6 and [puntaje]>=0"),
        ("CHECK de más", "ALTER TABLE Marcas ADD CONSTRAINT CK_QaExtra CHECK (Id > 0);", "CHECK", "Marcas.CK_QaExtra", "objeto", "*"),
        ("CHECK deshabilitado", "ALTER TABLE PuntajeCreditoLimites NOCHECK CONSTRAINT CK_PuntajeCreditoLimites_Puntaje;", "CHECK", "PuntajeCreditoLimites.CK_PuntajeCreditoLimites_Puntaje", "estado", "deshabilitada"),
        ("CHECK no confiable", "ALTER TABLE PuntajeCreditoLimites NOCHECK CONSTRAINT CK_PuntajeCreditoLimites_Puntaje; ALTER TABLE PuntajeCreditoLimites WITH NOCHECK CHECK CONSTRAINT CK_PuntajeCreditoLimites_Puntaje;", "CHECK", "PuntajeCreditoLimites.CK_PuntajeCreditoLimites_Puntaje", "estado", "no confiable (WITH NOCHECK)"),
        ("PK no agrupada", "ALTER TABLE LogsMora DROP CONSTRAINT PK_LogsMora; ALTER TABLE LogsMora ADD CONSTRAINT PK_LogsMora PRIMARY KEY NONCLUSTERED (Id);", "PK", "LogsMora.PK_LogsMora", "clase", "NONCLUSTERED"),
        ("PK que descarta duplicados", "ALTER TABLE LogsMora DROP CONSTRAINT PK_LogsMora; ALTER TABLE LogsMora ADD CONSTRAINT PK_LogsMora PRIMARY KEY CLUSTERED (Id) WITH (IGNORE_DUP_KEY = ON);", "PK", "LogsMora.PK_LogsMora", "IGNORE_DUP_KEY", "sí"),
        ("PK quitada", "ALTER TABLE LogsMora DROP CONSTRAINT PK_LogsMora;", "PK", "LogsMora.PK_LogsMora", "objeto", "no existe"),
        ("PK con otro nombre", "EXEC sp_rename N'PK_LogsMora', N'PK_QaOtra', N'OBJECT';", "PK", "LogsMora.PK_LogsMora", "nombre", "PK_QaOtra"),
        ("UNIQUE de más", "ALTER TABLE Garantes ADD CONSTRAINT UQ_QaExtra UNIQUE (Id, Apellido);", "UNIQUE", "Garantes.UQ_QaExtra", "objeto", "*"),
        ("índice quitado", "DROP INDEX IX_Cuotas_CreditoId_NumeroCuota ON Cuotas;", "INDICE", "Cuotas.IX_Cuotas_CreditoId_NumeroCuota", "objeto", "no existe"),
        ("índice de más", "CREATE INDEX IX_QaExtra ON Garantes (Apellido);", "INDICE", "Garantes.IX_QaExtra", "objeto", "*"),
        ("índice no único", "CREATE INDEX IX_Cuotas_CreditoId_NumeroCuota ON Cuotas (CreditoId, NumeroCuota) WITH (DROP_EXISTING = ON);", "INDICE", "Cuotas.IX_Cuotas_CreditoId_NumeroCuota", "único", "no"),
        ("índice con otro filtro", "CREATE UNIQUE INDEX IX_Clientes_TipoDocumento_NumeroDocumento ON Clientes (TipoDocumento, NumeroDocumento) WHERE IsDeleted = 1 WITH (DROP_EXISTING = ON);", "INDICE", "Clientes.IX_Clientes_TipoDocumento_NumeroDocumento", "filtro", "[isdeleted]=1"),
        ("índice sin filtro", "DROP INDEX IX_Clientes_TipoDocumento_NumeroDocumento ON Clientes; CREATE UNIQUE INDEX IX_Clientes_TipoDocumento_NumeroDocumento ON Clientes (TipoDocumento, NumeroDocumento);", "INDICE", "Clientes.IX_Clientes_TipoDocumento_NumeroDocumento", "filtro", EsquemaComparable.SinFiltro),
        ("índice con otro orden de columnas", "CREATE UNIQUE INDEX IX_Cuotas_CreditoId_NumeroCuota ON Cuotas (NumeroCuota, CreditoId) WITH (DROP_EXISTING = ON);", "INDICE", "Cuotas.IX_Cuotas_CreditoId_NumeroCuota", "columnas", "NumeroCuota, CreditoId"),
        ("índice descendente", "CREATE UNIQUE INDEX IX_Cuotas_CreditoId_NumeroCuota ON Cuotas (CreditoId, NumeroCuota DESC) WITH (DROP_EXISTING = ON);", "INDICE", "Cuotas.IX_Cuotas_CreditoId_NumeroCuota", "columnas", "CreditoId, NumeroCuota DESC"),
        ("índice con INCLUDE", "CREATE UNIQUE INDEX IX_Cuotas_CreditoId_NumeroCuota ON Cuotas (CreditoId, NumeroCuota) INCLUDE (FechaVencimiento) WITH (DROP_EXISTING = ON);", "INDICE", "Cuotas.IX_Cuotas_CreditoId_NumeroCuota", "INCLUDE", "FechaVencimiento"),
        ("índice deshabilitado", "ALTER INDEX IX_Cuotas_CreditoId_NumeroCuota ON Cuotas DISABLE;", "INDICE", "Cuotas.IX_Cuotas_CreditoId_NumeroCuota", "estado", "deshabilitado"),
        ("índice que descarta duplicados", "CREATE UNIQUE INDEX IX_Cuotas_CreditoId_NumeroCuota ON Cuotas (CreditoId, NumeroCuota) WITH (DROP_EXISTING = ON, IGNORE_DUP_KEY = ON);", "INDICE", "Cuotas.IX_Cuotas_CreditoId_NumeroCuota", "IGNORE_DUP_KEY", "sí"),
        ("índice con otro nombre", "EXEC sp_rename N'Cuotas.IX_Cuotas_CreditoId_NumeroCuota', N'IX_QaOtro', N'INDEX';", "INDICE", "Cuotas.IX_Cuotas_CreditoId_NumeroCuota", "nombre", "IX_QaOtro"),
        ("FK quitada", "ALTER TABLE CuotasAcuerdo DROP CONSTRAINT FK_CuotasAcuerdo_AcuerdosPago_AcuerdoPagoId;", "FK", "CuotasAcuerdo.FK_CuotasAcuerdo_AcuerdosPago_AcuerdoPagoId", "objeto", "no existe"),
        ("FK con otro ON DELETE", Fk("ON DELETE NO ACTION"), "FK", "CuotasAcuerdo.FK_CuotasAcuerdo_AcuerdosPago_AcuerdoPagoId", "ON DELETE", "NO ACTION"),
        ("FK con ON UPDATE", Fk("ON DELETE CASCADE ON UPDATE CASCADE"), "FK", "CuotasAcuerdo.FK_CuotasAcuerdo_AcuerdosPago_AcuerdoPagoId", "ON UPDATE", "CASCADE"),
        ("FK deshabilitada", "ALTER TABLE CuotasAcuerdo NOCHECK CONSTRAINT FK_CuotasAcuerdo_AcuerdosPago_AcuerdoPagoId;", "FK", "CuotasAcuerdo.FK_CuotasAcuerdo_AcuerdosPago_AcuerdoPagoId", "estado", "deshabilitada"),
        ("FK no confiable", Fk("ON DELETE CASCADE", "WITH NOCHECK "), "FK", "CuotasAcuerdo.FK_CuotasAcuerdo_AcuerdosPago_AcuerdoPagoId", "estado", "no confiable (WITH NOCHECK)"),
        ("migración pendiente", "DELETE FROM __EFMigrationsHistory WHERE MigrationId = (SELECT MAX(MigrationId) FROM __EFMigrationsHistory);", "MIGRACION", "*", "pendiente", "no aplicada"),
        ("hueco en el historial", "DELETE FROM __EFMigrationsHistory WHERE MigrationId = N'20251229042000_AddUniqueVigenteIndexProductosPrecios';", "MIGRACION", "20251229042000_AddUniqueVigenteIndexProductosPrecios", "hueco en el historial", "no aplicada"),
        ("migración desconocida", "INSERT INTO __EFMigrationsHistory VALUES (N'29990101000000_DeOtraVersion', N'10.0.0');", "MIGRACION", "29990101000000_DeOtraVersion", "desconocida para este código", "aplicada"),
        ("historial inexistente", "DROP TABLE __EFMigrationsHistory;", "MIGRACION", "__EFMigrationsHistory", "tabla", "no existe"),
        ("vista", "CREATE VIEW vw_QaExtra AS SELECT Id FROM Marcas;", "OBJETO", "vw_QaExtra", "objeto", "*"),
        ("trigger", "CREATE TRIGGER tr_QaExtra ON Marcas AFTER INSERT AS SET NOCOUNT ON;", "OBJETO", "Marcas.tr_QaExtra", "objeto", "*"),
        ("secuencia", "CREATE SEQUENCE sq_QaExtra START WITH 1;", "OBJETO", "sq_QaExtra", "objeto", "*"),
        ("conocida que cambió de valor", "ALTER TABLE ListasPrecios ALTER COLUMN MargenMinimoPorcentaje decimal(10,2) NULL;", "COLUMNA", "ListasPrecios.MargenMinimoPorcentaje", "tipo", "decimal(10,2)"),
    ];

    private static string Fk(string acciones, string modo = "") => $"""
        ALTER TABLE CuotasAcuerdo DROP CONSTRAINT FK_CuotasAcuerdo_AcuerdosPago_AcuerdoPagoId;
        ALTER TABLE CuotasAcuerdo {modo}ADD CONSTRAINT FK_CuotasAcuerdo_AcuerdosPago_AcuerdoPagoId FOREIGN KEY (AcuerdoPagoId) REFERENCES AcuerdosPago (Id) {acciones};
        """;

    [RequiresEnvVarFact(BaseEsquemaFixture.Variable)]
    public async Task CadaDivergenciaProvocada_SeDetectaUnaSolaVez()
    {
        await using var c = await AbrirAsync();
        var fallas = new List<string>();
        salida.WriteLine("| Divergencia | Detectada como | Esperado | En la base | Nuevas | Resueltas |\n|---|---|---|---|---|---|");
        foreach (var caso in Divergencias)
        {
            var r = await ProvocarAsync(c, caso.Sql);
            var d = r.Nuevas.FirstOrDefault();
            // Una conocida que cambia de valor sale de las conocidas; en el resto, las conocidas siguen siendo las mismas.
            var ok = r.Nuevas.Count == 1 && r.Resueltas.Count == 0 && d!.Clase == caso.Clase && d.Propiedad == caso.Propiedad
                && (caso.Objeto == "*" || d.Objeto == caso.Objeto) && (caso.Fisico == "*" || d.Fisico == caso.Fisico);
            salida.WriteLine($"| {caso.Caso} | {d?.Clase} {d?.Objeto} · {d?.Propiedad} | {d?.Esperado} | {d?.Fisico} | {r.Nuevas.Count} | {r.Resueltas.Count} |");
            if (!ok) fallas.Add($"{caso.Caso}: {string.Join(" // ", r.Nuevas.Concat(r.Resueltas))}");
        }
        Assert.True(fallas.Count == 0, string.Join("\n", fallas));
        SinNovedades(await CompararAsync(c));
    }

    [RequiresEnvVarFact(BaseEsquemaFixture.Variable)]
    public async Task UnaConocidaQueYaNoAparece_SeInformaComoResuelta()
    {
        await using var c = await AbrirAsync();
        var r = await ProvocarAsync(c, "DROP INDEX IX_RMAs_Estado ON RMAs;");
        Assert.Empty(r.Nuevas);
        Assert.Equal("RMAs.IX_RMAs_Estado", Assert.Single(r.Resueltas).Objeto);
    }

    [RequiresEnvVarFact(BaseEsquemaFixture.Variable)]
    public async Task LoQueNoEsUnaDivergencia_NoSeInforma()
    {
        (string Caso, string Sql)[] neutros =
        [
            ("estadísticas", "CREATE STATISTICS st_Qa ON Clientes (Nombre);"),
            ("compresión de página", "ALTER TABLE Clientes REBUILD WITH (DATA_COMPRESSION = PAGE);"),
            ("factor de relleno", "ALTER INDEX IX_Cuotas_CreditoId_NumeroCuota ON Cuotas REBUILD WITH (FILLFACTOR = 80);"),
            ("nombre de un DEFAULT", "DECLARE @n nvarchar(200) = (SELECT d.name FROM sys.default_constraints d JOIN sys.columns c ON c.default_object_id = d.object_id WHERE d.parent_object_id = OBJECT_ID(N'Productos') AND c.name = N'CostoEnvio'); EXEC sp_rename @n, N'DF_QaOtro', N'OBJECT';"),
            ("mismo CHECK escrito de otra forma", "ALTER TABLE PuntajeCreditoLimites DROP CONSTRAINT CK_PuntajeCreditoLimites_Puntaje; ALTER TABLE PuntajeCreditoLimites ADD CONSTRAINT CK_PuntajeCreditoLimites_Puntaje CHECK ((([puntaje] <= 5)) AND [PUNTAJE] >= 0);"),
            ("numeric en lugar de decimal", "ALTER TABLE LogsMora ALTER COLUMN TotalMora numeric(18,2) NOT NULL;"),
            ("diagramas de SSMS", "CREATE TABLE sysdiagrams (name sysname NOT NULL, diagram_id int IDENTITY PRIMARY KEY); EXEC sys.sp_addextendedproperty @name=N'microsoft_database_tools_support', @value=1, @level0type=N'SCHEMA', @level0name=N'dbo', @level1type=N'TABLE', @level1name=N'sysdiagrams';"),
            ("datos", "INSERT INTO Marcas (Codigo, Nombre, Activo, CreatedAt, IsDeleted) VALUES (N'QA', N'QA', 1, SYSUTCDATETIME(), 0);"),
        ];
        await using var c = await AbrirAsync();
        foreach (var (caso, sql) in neutros)
        {
            var r = await ProvocarAsync(c, sql);
            salida.WriteLine($"{caso}: {r.Nuevas.Count} nuevas, {r.Resueltas.Count} resueltas");
            Assert.True(r.Nuevas.Count == 0 && r.Resueltas.Count == 0, $"{caso}\n{r.Informe()}");
        }
    }

    [RequiresEnvVarFact(BaseEsquemaFixture.Variable)]
    public async Task BaseConOtraIntercalacion_SinNovedades()
    {
        // La colación del servidor o de la base no es una divergencia; la de una columna suelta, sí (ver «colación»).
        var otra = fixture.Base + "_es";
        try
        {
            await BaseEsquemaFixture.CrearMigradaAsync(otra, "Modern_Spanish_CI_AS");
            await using var c = await AbrirAsync(BaseEsquemaFixture.Cadena(otra));
            SinNovedades(await CompararAsync(c));
        }
        finally
        {
            await BaseEsquemaFixture.BorrarAsync(otra);
        }
    }

    /// <summary>
    /// Una base instalada que todavía no se migró: contra el modelo, lo pendiente se anuncia como tal y nada de lo conocido pasa a «resuelto»;
    /// contra otra base en la misma versión solo aparece lo que realmente cambió.
    /// </summary>
    [RequiresEnvVarFact(BaseEsquemaFixture.Variable)]
    public async Task BaseEnUnaVersionAnterior_SeComparaContraOtraDeLaMismaVersion()
    {
        var anterior = fixture.Base + "_ant";
        var pendientes = 19;
        try
        {
            await BaseEsquemaFixture.CrearMigradaAsync(anterior, intercalacion: null, hasta: Modelo.Value.Migraciones[^(pendientes + 1)]);
            await using var c = await AbrirAsync(BaseEsquemaFixture.Cadena(anterior));

            var contraElModelo = await CompararAsync(c);
            Assert.Equal(pendientes, contraElModelo.Nuevas.Count(d => d is { Clase: "MIGRACION", Propiedad: "pendiente" }));
            Assert.Empty(contraElModelo.Resueltas);
            Assert.Contains($"migraciones sin aplicar: {pendientes}.", contraElModelo.Informe());
            salida.WriteLine($"contra el modelo: {contraElModelo.Nuevas.Count} nuevas ({pendientes} migraciones pendientes), {contraElModelo.Conocidas.Count} conocidas");

            var referencia = EsquemaComparable.DesdeCatalogo(await BaseEsquemaFixture.ExportarAsync(c), "referencia");
            await using var t = (SqlTransaction)await c.BeginTransactionAsync();
            await BaseEsquemaFixture.EjecutarAsync(c, t, "ALTER TABLE Garantes ALTER COLUMN Domicilio nvarchar(100) NULL;");
            var contraReferencia = ComparadorEsquema.Comparar(referencia,
                EsquemaComparable.DesdeCatalogo(await BaseEsquemaFixture.ExportarAsync(c, t), "instalada"), LineaBase.Vacia);
            Assert.Equal(("Garantes.Domicilio", "tipo"), (Assert.Single(contraReferencia.Hallazgos).Diferencia.Objeto, contraReferencia.Nuevas[0].Propiedad));
        }
        finally
        {
            await BaseEsquemaFixture.BorrarAsync(anterior);
        }
    }

    [RequiresEnvVarFact(BaseEsquemaFixture.Variable)]
    public async Task AlcanzaConVerDefinicionesYLeerElHistorial_YSinEsoSeRechaza()
    {
        const string clave = "Qa#Esquema-Minimo9";
        var minimo = fixture.Base + "_min";
        var lector = fixture.Base + "_lec";
        string Como(string login) => new SqlConnectionStringBuilder(BaseEsquemaFixture.Cadena(fixture.Base)) { UserID = login, Password = clave }.ConnectionString;
        try
        {
            await BaseEsquemaFixture.EjecutarAsync(fixture.Base, $"""
                CREATE LOGIN [{minimo}] WITH PASSWORD = N'{clave}', CHECK_POLICY = OFF; CREATE USER [{minimo}] FOR LOGIN [{minimo}];
                GRANT VIEW DEFINITION TO [{minimo}]; GRANT SELECT ON dbo.__EFMigrationsHistory TO [{minimo}];
                CREATE LOGIN [{lector}] WITH PASSWORD = N'{clave}', CHECK_POLICY = OFF; CREATE USER [{lector}] FOR LOGIN [{lector}];
                ALTER ROLE db_datareader ADD MEMBER [{lector}];
                """);

            await using var admin = await AbrirAsync();
            await using var c = await AbrirAsync(Como(minimo));
            Assert.Equal(await BaseEsquemaFixture.ExportarAsync(admin), await BaseEsquemaFixture.ExportarAsync(c));
            SinNovedades(await CompararAsync(c));
            // Con ese usuario no se puede leer ni escribir un solo dato del negocio.
            foreach (var prohibido in new[] { "SELECT COUNT(*) FROM Clientes;", "DELETE FROM __EFMigrationsHistory;", "CREATE TABLE QaNoDebe (Id int);" })
                await Assert.ThrowsAsync<SqlException>(() => BaseEsquemaFixture.EjecutarAsync(c, null, prohibido));

            // El usuario de la aplicación ve tablas y columnas pero no las definiciones: se rechaza en vez de informar cientos de faltantes.
            await using var sinDefinicion = await AbrirAsync(Como(lector));
            await Assert.ThrowsAsync<EsquemaNoVerificableException>(() => CompararAsync(sinDefinicion));
        }
        finally
        {
            foreach (var login in new[] { minimo, lector })
                await BaseEsquemaFixture.EjecutarAsync(fixture.Base, $"IF USER_ID(N'{login}') IS NOT NULL DROP USER [{login}]; IF SUSER_ID(N'{login}') IS NOT NULL DROP LOGIN [{login}];");
        }
    }

    private static async Task<ResultadoComparacion> ProvocarAsync(SqlConnection c, string sql)
    {
        await using var t = (SqlTransaction)await c.BeginTransactionAsync();
        await BaseEsquemaFixture.EjecutarAsync(c, t, sql);
        var r = await CompararAsync(c, t);
        await t.RollbackAsync();
        return r;
    }
}
