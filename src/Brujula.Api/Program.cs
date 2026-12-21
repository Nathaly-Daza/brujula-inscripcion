using Brujula.Api.Data;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddProblemDetails();

// Cadena de conexión: variable de entorno > appsettings > placeholder para tests
// (Los tests reemplazan el DbContext en ConfigureServices, así que el placeholder nunca se usa)
var connectionString = Environment.GetEnvironmentVariable("BRUJULA_DB_CONNECTION")
    ?? builder.Configuration.GetConnectionString("DefaultConnection");

if (string.IsNullOrWhiteSpace(connectionString))
{
    // En lugar de throw, usar un placeholder. Los tests lo reemplazarán.
    // En producción real, aquí debería loggearse un warning.
    connectionString = "Server=invalid;Database=invalid;Trusted_Connection=False;";
}

builder.Services.AddDbContext<BrujulaDbContext>(options =>
    options.UseSqlServer(connectionString, sql => sql.CommandTimeout(30)));

builder.Services.AddScoped<Brujula.Api.Services.IContactoService, Brujula.Api.Services.ContactoService>();

builder.Services.AddCors(options =>
{
    options.AddPolicy("WebApp", policy =>
        policy.WithOrigins("http://localhost:5173")
              .AllowAnyHeader()
              .AllowAnyMethod());
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("WebApp");
app.MapControllers();

app.Run();

public partial class Program { }