using System.Net;
using System.Net.Http.Headers;
using Microsoft.EntityFrameworkCore;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Planillas;
using TheBuryProject.Tests.Helpers;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// «Importar planilla» (Q-43) de punta a punta por HTTP real (datos sintéticos): una sola ventana en el listado que crea lo que no
/// existe y cambia lo que ya existe; la misma planilla crea y cambia, se aplica toda junta y se deshace toda junta; subirla otra vez no
/// cambia nada; sin archivo, el listado vuelve con la ventana abierta y el error junto al campo; las planillas de antes se rechazan.
/// </summary>
public partial class PlanillasHttpTests
{
    [Fact]
    public async Task SubirPlanilla_CreaYCambiaALaVez_SeAplicaTodaJunta_YDeshacerVuelveTodoAtras()
    {
        await _factory.SeedTestUserAsync();
        var queda = await ClienteAsync("Mixtaqa Queda");
        var cambia = await ClienteAsync("Mixtaqa Cambia");
        using var client = _factory.CreateAuthenticatedClient();

        // Una sola ventana para importar, con las dos descargas; las de antes ya no están.
        var pantalla = Ventana(await PaginaAsync(client, "/Cliente?SearchTerm=Mixtaqa"), "planillas-importar-cliente")!;
        Assert.Contains("Crea los que no existen y cambia los que ya están.", pantalla);
        Assert.Contains("Lo que ves en la lista, en Excel", pantalla);
        Assert.Contains("Vacía, para cargar nuevos", pantalla);
        foreach (var id in new[] { "id=\"planilla-cliente-form\"", "id=\"planilla-cliente-subir\"", "id=\"planilla-cliente-archivo\"", "id=\"planilla-cliente-archivo-ayuda\"" })
            Assert.Contains(id, pantalla);
        Assert.Contains("form=\"planilla-cliente-form\"", pantalla); // «Subir y revisar», en el pie de la ventana
        Assert.DoesNotContain("Cambiar datos con una planilla", pantalla);
        Assert.DoesNotContain("Dar de alta con una planilla", pantalla);
        Assert.DoesNotContain("/Planillas/SubirAlta", pantalla);

        // La vacía trae solo el encabezado; lo filtrado, los registros con su Id.
        var vacia = LeerCsv(await (await client.GetAsync("/Planillas/Descargar?entidad=Cliente&vacia=true&formato=Csv")).Content.ReadAsByteArrayAsync());
        Assert.Equal(PlanillaUnica.Encabezados(EntidadMaestra.Cliente), vacia.Encabezado);
        Assert.Empty(vacia.Filas);
        var planilla = LeerCsv(await (await client.GetAsync("/Planillas/Descargar?entidad=Cliente&SearchTerm=Mixtaqa&formato=Csv")).Content.ReadAsByteArrayAsync());
        Assert.Equal(new[] { queda.Id, cambia.Id }.Order(), planilla.Filas.Select(f => int.Parse(planilla.Valor(f, "Id"))).Order());

        // La misma planilla cambia uno y suma otro nuevo, en una fila con el Id vacío.
        planilla.Poner(planilla.De("Mixtaqa Cambia"), "Localidad", "Lobos");
        var documento = Documento();
        planilla.Filas.Add(PlanillaUnicaPrueba.Fila(EntidadMaestra.Cliente,
            [.. DatosDeCliente, ("NumeroDocumento", documento), ("Apellido", "Mixtaqa Nueva"), ("Nombre", "Eva")]));
        var archivo = planilla.Csv();
        var lote = LoteDe(await SubirAsync(client, EntidadMaestra.Cliente, archivo, "clientes.csv"));
        Task<Cliente?> NuevaAsync() => LeerAsync(db => db.Clientes.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(c => c.NumeroDocumento == documento));

        var previa = await PaginaAsync(client, $"/Planillas/Lote/{lote}");
        Assert.Contains("<strong>1</strong> para crear", previa);
        Assert.Contains("<strong>1</strong> para cambiar", previa);
        Assert.Contains("<strong>1</strong> sin cambios", previa);
        Assert.Contains("<strong>0</strong> con errores", previa);
        Assert.Contains("Qué se va a crear", previa);
        Assert.Contains("Qué va a cambiar", previa);
        Assert.Contains("Mixtaqa Nueva", previa);
        Assert.Contains("Se van a crear 1 cliente y cambiar 1 cliente tal como se ve en esta página.", previa);
        Assert.Null(await NuevaAsync()); // la vista previa no crea ni cambia nada
        Assert.Equal("Ciudad", await LeerAsync(db => db.Clientes.Where(c => c.Id == cambia.Id).Select(c => c.Localidad).SingleAsync()));
        // Sin filas con error, no hay nada para bajar.
        var sinErrores = await client.GetAsync($"/Planillas/Errores/{lote}?formato=Csv");
        Assert.Contains("Esta planilla no tiene filas para corregir.", await PaginaAsync(client, sinErrores.Headers.Location!.OriginalString));

        var aplicado = await PostAsync(client, "Aplicar", lote, EntidadMaestra.Cliente);
        Assert.Contains("Se aplicó la planilla: se creó 1 cliente y se cambió 1 cliente.", await PaginaAsync(client, aplicado.Headers.Location!.OriginalString));
        Assert.NotNull(await NuevaAsync());
        Assert.Equal("Lobos", await LeerAsync(db => db.Clientes.Where(c => c.Id == cambia.Id).Select(c => c.Localidad).SingleAsync()));
        Assert.Contains("1 creado y 1 cambiado", Ventana(await PaginaAsync(client, "/Cliente"), "planillas-importar-cliente"));

        // La misma planilla otra vez: todo está como dice, así que no cambia nada.
        var repetida = await PaginaAsync(client, $"/Planillas/Lote/{LoteDe(await SubirAsync(client, EntidadMaestra.Cliente, archivo, "clientes.csv"))}");
        Assert.Contains("<strong>3</strong> sin cambios", repetida);
        Assert.Contains("La planilla no trae nada para crear ni para cambiar", repetida);

        // Deshacer: da de baja lo que creó y vuelve lo que cambió a los datos de antes, todo junto.
        var deshecha = await PostAsync(client, "Deshacer", lote, EntidadMaestra.Cliente);
        var resultado = await PaginaAsync(client, deshecha.Headers.Location!.OriginalString);
        Assert.Contains("Se deshizo la planilla: 1 cliente dado de baja y 1 cliente vuelto a sus datos de antes.", resultado);
        Assert.Contains("Planilla deshecha: se volvió todo atrás", resultado);
        Assert.True((await NuevaAsync())!.IsDeleted);
        Assert.Equal("Ciudad", await LeerAsync(db => db.Clientes.Where(c => c.Id == cambia.Id).Select(c => c.Localidad).SingleAsync()));
        Assert.Equal(EstadoImportacionLote.Deshecho, await EstadoDelLoteAsync(lote));
        Assert.Contains("1 creado y 1 cambiado, todo vuelto atrás", Ventana(await PaginaAsync(client, "/Cliente"), "planillas-importar-cliente"));
    }

    [Fact]
    public async Task SubirSinArchivo_DiceElErrorJuntoAlCampo_YNoArmaVistaPrevia()
    {
        await _factory.SeedUserWithPlanillasCambiarAsync();
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasCambiarUserId);

        // El campo es obligatorio y su error (vacío) está al lado, para que el script lo complete sin el globo del navegador.
        var listado = await PaginaAsync(client, "/Proveedor");
        var pantalla = Ventana(listado, "planillas-importar-proveedor")!;
        Assert.Contains("data-planilla-archivo-error=\"planilla-proveedor-archivo-error\"", pantalla);
        Assert.Contains("aria-invalid=\"false\"", pantalla);
        Assert.Contains("<p id=\"planilla-proveedor-archivo-error\" class=\"field-validation-error\"></p>", pantalla);
        Assert.False(SeAbreAlCargar(pantalla));
        Assert.Contains("/js/planilla-archivo.js", listado);

        // Sin JavaScript (o si el navegador no lo frenó), el servidor vuelve al listado con la ventana abierta y lo dice en el mismo lugar.
        var contenido = new MultipartFormDataContent
        {
            { new StringContent(await TokenAsync(client, "/Proveedor")), "__RequestVerificationToken" },
            { new StringContent(EntidadMaestra.Proveedor.ToString()), "entidad" },
        };
        var subida = await client.PostAsync("/Planillas/Subir", contenido);
        Assert.Equal(HttpStatusCode.Redirect, subida.StatusCode);
        Assert.Equal("/Proveedor", subida.Headers.Location!.OriginalString);
        var listadoConError = await PaginaAsync(client, subida.Headers.Location!.OriginalString);
        var conError = Ventana(listadoConError, "planillas-importar-proveedor")!;
        Assert.True(SeAbreAlCargar(conError));
        Assert.Contains("<p id=\"planilla-proveedor-archivo-error\" class=\"field-validation-error\">Elegí el archivo de la planilla.</p>", conError);
        Assert.Contains("aria-describedby=\"planilla-proveedor-archivo-ayuda planilla-proveedor-archivo-error\" aria-invalid=\"true\"", conError);
        Assert.Contains("autofocus", conError);
        Assert.DoesNotContain("<span>Elegí el archivo de la planilla.</span>", listadoConError); // no va en el cartel de errores de arriba

        // Un archivo vacío es lo mismo.
        var vacio = new MultipartFormDataContent
        {
            { new StringContent(await TokenAsync(client, "/Proveedor")), "__RequestVerificationToken" },
            { new StringContent(EntidadMaestra.Proveedor.ToString()), "entidad" },
        };
        var parte = new ByteArrayContent([]);
        parte.Headers.ContentType = new MediaTypeHeaderValue("text/csv");
        vacio.Add(parte, "archivo", "vacio.csv");
        var subidaVacia = await client.PostAsync("/Planillas/Subir", vacio);
        Assert.Contains("Elegí el archivo de la planilla.</p>", await PaginaAsync(client, subidaVacia.Headers.Location!.OriginalString));
        Assert.Equal(0, await LeerAsync(db => db.ImportacionLotes.CountAsync(l => l.ArchivoNombre == "vacio.csv")));
    }

    [Fact]
    public async Task LaPlanillaCambiarDatosDeAntes_SeRechaza_YNoArmaVistaPrevia()
    {
        await _factory.SeedUserWithPlanillasCambiarAsync();
        var proveedor = await ProveedorAsync("Antesqa Datos SRL");
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasCambiarUserId);
        var csv = PlanillaUnicaPrueba.Csv(PerfilPlanilla.Datos.Encabezados(EntidadMaestra.Proveedor), [[proveedor.Id.ToString()]]);

        var subida = await SubirAsync(client, EntidadMaestra.Proveedor, csv, "cambiar-datos-viejo.csv");

        Assert.Equal(HttpStatusCode.Redirect, subida.StatusCode);
        Assert.Contains(PlanillaService.MensajePlanillaDeAntes, await PaginaAsync(client, subida.Headers.Location!.OriginalString));
        Assert.Equal(0, await LeerAsync(db => db.ImportacionLotes.CountAsync(l => l.ArchivoNombre == "cambiar-datos-viejo.csv")));
    }
}
