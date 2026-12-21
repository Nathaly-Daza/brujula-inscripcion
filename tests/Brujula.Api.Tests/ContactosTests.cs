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
    private const string Token = "demo-token-2026";

    // Lee la contraseña de .env en la raíz del repo (nunca hardcodeada)
    private static string GetConnectionString()
    {
        var fromEnv = Environment.GetEnvironmentVariable("BRUJULA_TEST_DB_CONNECTION");
        if (!string.IsNullOrWhiteSpace(fromEnv)) return fromEnv;

        // Sube desde el bin de tests hasta la raíz del repo
        var dir = Directory.GetCurrentDirectory();
        for (int i = 0; i < 8 && dir != null; i++)
        {
            var envPath = Path.Combine(dir, ".env");
            if (File.Exists(envPath))
            {
                var lines = File.ReadAllLines(envPath);
                var saPass = lines
                    .FirstOrDefault(l => l.StartsWith("SA_PASSWORD="))?
                    .Substring("SA_PASSWORD=".Length)?
                    .Trim();
                if (!string.IsNullOrWhiteSpace(saPass))
                    return $"Server=127.0.0.1,1433;Database=BrujulaTest;User Id=sa;Password={saPass};TrustServerCertificate=True;Encrypt=False;";
            }
            dir = Directory.GetParent(dir)?.FullName;
        }

        throw new InvalidOperationException(
            "No se encontró SA_PASSWORD. Define BRUJULA_TEST_DB_CONNECTION o crea un .env en la raíz.");
    }

    public ContactosTests(WebApplicationFactory<Program> factory)
    {
        var conn = GetConnectionString();
        _factory = factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.ConfigureServices(services =>
            {
                var descriptor = services.SingleOrDefault(d =>
                    d.ServiceType == typeof(DbContextOptions<BrujulaDbContext>));
                if (descriptor != null) services.Remove(descriptor);

                services.AddDbContext<BrujulaDbContext>(opt => opt.UseSqlServer(conn));

                var sp = services.BuildServiceProvider();
                using var scope = sp.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<BrujulaDbContext>();
                db.Database.EnsureDeleted();
                db.Database.EnsureCreated();
            });
        });
    }

    private HttpClient Client() => _factory.CreateClient();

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

    // 6. GET enmascara correo y celular
    [Fact]
    public async Task GET_EnmascaraCorreoYCelular()
    {
        await PostAsync(BodyValido("mask.test@correo.com"));

        var client = Client();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token);
        var resp = await client.GetAsync("/api/contactos?correo=mask.test@correo.com");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);

        var json = await resp.Content.ReadAsStringAsync();
        Assert.Contains("xxxx", json);
        Assert.DoesNotContain("mask.test@correo.com", json);
        Assert.DoesNotContain("3104567812", json);
    }

    // 7. GET sin token → 401
    [Fact]
    public async Task GET_SinToken_Devuelve401()
    {
        var client = Client();
        var resp = await client.GetAsync("/api/contactos");
        Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
    }

    // 8. Filtro por ciudad
    [Fact]
    public async Task GET_FiltroCiudad_DevuelveSoloDeEsaCiudad()
    {
        await PostAsync(BodyValido("ciudad1@correo.com")); // Bogotá
        var bodyCali = new
        {
            nombre = "Cali Test",
            correo = "ciudad.cali@correo.com",
            ciudad = "Cali",
            campana = "BF-2026",
            versionPolitica = "PTD-2026-03",
            canales = new[] { "correo" }
        };
        await PostAsync(bodyCali);

        var client = Client();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token);
        var resp = await client.GetAsync("/api/contactos?ciudad=Cali");
        var json = await resp.Content.ReadAsStringAsync();
        Assert.Contains("Cali", json);
        Assert.DoesNotContain("Bogotá", json);
    }

    // 9. Filtro por canal
    [Fact]
    public async Task GET_FiltroCanal_DevuelveSoloConEseCanalVigente()
    {
        var bodyWhats = new
        {
            nombre = "Solo WhatsApp",
            correo = "solo.wa@correo.com",
            celular = "3001234567",
            ciudad = "Bogotá",
            campana = "BF-2026",
            versionPolitica = "PTD-2026-03",
            canales = new[] { "whatsapp" }
        };
        await PostAsync(bodyWhats);
        await PostAsync(BodyValido("solo.correo@correo.com"));

        var client = Client();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token);
        var resp = await client.GetAsync("/api/contactos?canal=whatsapp");
        var json = await resp.Content.ReadAsStringAsync();
        Assert.Contains("Solo WhatsApp", json);
        Assert.DoesNotContain("solo.correo", json);
    }

    // 10. Error 400 con application/problem+json
    [Fact]
    public async Task POST_ValidacionFallida_DevuelveProblemDetails()
    {
        var resp = await PostAsync(new
        {
            nombre = "X",
            correo = "mal",
            ciudad = "Bogotá",
            campana = "BF-2026",
            versionPolitica = "PTD-2026-03",
            canales = new[] { "correo" }
        });
        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
        var contentType = resp.Content.Headers.ContentType?.MediaType;
        Assert.Equal("application/problem+json", contentType);
    }

    // 11. Paginación keyset
    [Fact]
    public async Task GET_PaginacionKeyset_DevuelveNextCursor()
    {
        for (int i = 0; i < 5; i++)
            await PostAsync(BodyValido($"pag{i}@correo.com"));

        var client = Client();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token);
        var resp = await client.GetAsync("/api/contactos?pageSize=2");
        var json = await resp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(json.GetProperty("hasMore").GetBoolean());
        Assert.True(json.GetProperty("nextCursor").GetInt32() > 0);
    }

    // 12. Revocatoria + nueva inscripción en la misma campaña → nueva autorización registrada
    [Fact]
    public async Task POST_TrasRevocatoria_MismaCampana_RegistraNuevaAutorizacion()
    {
        var correo = "revoc.test@correo.com";
        var body = BodyValido(correo);

        // 1. Primera inscripción
        var r1 = await PostAsync(body);
        Assert.Equal(HttpStatusCode.Created, r1.StatusCode);
        var j1 = await r1.Content.ReadFromJsonAsync<JsonElement>();
        var contactoId = j1.GetProperty("id").GetInt32();

        // 2. Simular revocatoria directamente en BD (como si viniera de línea de servicio)
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BrujulaDbContext>();
            db.Autorizaciones.Add(new Brujula.Api.Models.Autorizacion
            {
                ContactoId = contactoId,
                Canal = "correo",
                Tipo = "revoca",
                VersionPolitica = "PTD-2026-03",
                Campana = null,
                Origen = "linea_servicio",
                FechaUtc = DateTime.UtcNow,
            });
            await db.SaveChangesAsync();
        }

        // 3. Volver a inscribirse en la MISMA campaña
        var r2 = await PostAsync(body);
        Assert.Equal(HttpStatusCode.Created, r2.StatusCode);

        // 4. Verificar 3 eventos. Ordenar por Id (auto-incremental) para evitar
        // empates de FechaUtc en el mismo milisegundo.
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BrujulaDbContext>();
            var eventos = db.Autorizaciones
                .Where(a => a.ContactoId == contactoId && a.Canal == "correo")
                .OrderBy(a => a.Id)
                .ToList();
            Assert.Equal(3, eventos.Count);
            Assert.Equal("otorga", eventos[0].Tipo);
            Assert.Equal("revoca", eventos[1].Tipo);
            Assert.Equal("otorga", eventos[2].Tipo);
        }
    }
}