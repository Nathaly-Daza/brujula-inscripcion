using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Brujula.Api.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Brujula.Api.Tests;

public class ContactosTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;
    private const string ConnectionString =
        "Server=127.0.0.1,1433;Database=BrujulaTest;User Id=sa;Password=SqlServer2026!Nath;TrustServerCertificate=True;Encrypt=False;";
    private const string Token = "demo-token-2026";

    public ContactosTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.ConfigureServices(services =>
            {
                // Reemplazar el DbContext con el de test
                var descriptor = services.SingleOrDefault(d =>
                    d.ServiceType == typeof(DbContextOptions<BrujulaDbContext>));
                if (descriptor != null) services.Remove(descriptor);

                services.AddDbContext<BrujulaDbContext>(opt =>
                    opt.UseSqlServer(ConnectionString));

                // Asegurar la base limpia al arrancar
                var sp = services.BuildServiceProvider();
                using var scope = sp.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<BrujulaDbContext>();
                db.Database.EnsureDeleted();
                db.Database.EnsureCreated();
            });
        });
    }

    private HttpClient Client()
    {
        var c = _factory.CreateClient();
        return c;
    }

    private async Task<HttpResponseMessage> PostAsync(object body)
    {
        var client = Client();
        return await client.PostAsJsonAsync("/api/contactos", body);
    }

    private static object BodyValido(string correo = "valeria.pineda@correo.com") => new
    {
        nombre = "Valeria Pineda Rojas",
        correo = correo,
        celular = "3104567812",
        ciudad = "Bogotá",
        campana = "BF-2026",
        versionPolitica = "PTD-2026-03",
        canales = new[] { "correo", "whatsapp" }
    };

    // 1. POST con datos válidos → 201
    [Fact]
    public async Task POST_DatosValidos_Devuelve201()
    {
        var resp = await PostAsync(BodyValido("ana.torres@correo.com"));
        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
    }

    // 2. POST dos veces con el mismo correo → misma inscripción, sin duplicar Contacto
    //    (LA prueba clave que mitiga el incidente del Black Friday)
    [Fact]
    public async Task POST_MismoCorreoDosVeces_NoDuplicaContacto()
    {
        var correo = "dup.check@correo.com";
        var r1 = await PostAsync(BodyValido(correo));
        var r2 = await PostAsync(BodyValido(correo));
        Assert.Equal(HttpStatusCode.Created, r1.StatusCode);
        Assert.Equal(HttpStatusCode.Created, r2.StatusCode);

        var j1 = await r1.Content.ReadFromJsonAsync<JsonElement>();
        var j2 = await r2.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(j1.GetProperty("id").GetInt32(), j2.GetProperty("id").GetInt32());
    }

    // 3. POST con el mismo correo pero con MAYÚSCULAS y ESPACIOS → mismo Contacto
    //    (glosario: "el contacto se identifica por su correo sin importar mayúsculas ni espacios")
    [Fact]
    public async Task POST_CorreoConMayusculasYEspacios_ReutilizaContacto()
    {
        var r1 = await PostAsync(BodyValido("case.test@correo.com"));
        var body2 = BodyValido("  CASE.TEST@Correo.com  ");
        var r2 = await PostAsync(body2);

        Assert.Equal(HttpStatusCode.Created, r1.StatusCode);
        Assert.Equal(HttpStatusCode.Created, r2.StatusCode);

        var j1 = await r1.Content.ReadFromJsonAsync<JsonElement>();
        var j2 = await r2.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(j1.GetProperty("id").GetInt32(), j2.GetProperty("id").GetInt32());
    }

    // 4. POST autorizando WhatsApp sin celular → 400
    [Fact]
    public async Task POST_WhatsappSinCelular_Devuelve400()
    {
        var body = new
        {
            nombre = "Sin Celular",
            correo = "sin.celular@correo.com",
            ciudad = "Cali",
            campana = "BF-2026",
            versionPolitica = "PTD-2026-03",
            canales = new[] { "whatsapp" }
        };
        var resp = await PostAsync(body);
        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
    }

    // 5. POST con versión de política vieja → 400
    [Fact]
    public async Task POST_VersionPoliticaObsoleta_Devuelve400()
    {
        var body = new
        {
            nombre = "Politica Vieja",
            correo = "vieja@correo.com",
            ciudad = "Medellín",
            campana = "BF-2026",
            versionPolitica = "PTD-2024-07",
            canales = new[] { "correo" }
        };
        var resp = await PostAsync(body);
        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
    }

    // 6. GET enmascara correo y celular (requisito 6)
    [Fact]
    public async Task GET_EnmascaraCorreoYCelular()
    {
        await PostAsync(BodyValido("mask.test@correo.com"));

        var client = Client();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token);
        var resp = await client.GetAsync("/api/contactos?correo=mask.test@correo.com");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);

        var json = await resp.Content.ReadAsStringAsync();
        Assert.Contains("xxxx", json);              // contiene enmascarado
        Assert.DoesNotContain("mask.test@correo.com", json); // NO contiene correo completo
        Assert.DoesNotContain("3104567812", json);  // NO contiene celular completo
    }

    // 7. GET sin token → 401
    [Fact]
    public async Task GET_SinToken_Devuelve401()
    {
        var client = Client();
        var resp = await client.GetAsync("/api/contactos");
        Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
    }
}