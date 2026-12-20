using Brujula.Api.Data;
using Brujula.Api.Dtos;
using Brujula.Api.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Brujula.Api.Services;

public class ContactoService : IContactoService
{
    private readonly BrujulaDbContext _db;

    // Según el enunciado
    private static readonly string[] CiudadesValidas = { "Bogotá", "Medellín", "Cali", "Barranquilla", "Bucaramanga", "Otra" };
    private static readonly string[] CampanasActivas = { "BF-2026", "NAV-2026" };
    private const string VersionPoliticaVigente = "PTD-2026-03";
    private static readonly string[] CanalesValidos = { "correo", "whatsapp" };

    public ContactoService(BrujulaDbContext db) { _db = db; }

    public async Task<(ContactoResponse? ok, Dictionary<string, string[]>? errores)> CrearAsync(CrearContactoRequest req)
    {
        var errores = Validar(req);
        if (errores.Count > 0) return (null, errores);

        var correoNormalizado = req.Correo.Trim().ToLowerInvariant();
        var canales = req.Canales.Select(c => c.Trim().ToLowerInvariant()).Distinct().ToList();
        var ahoraUtc = DateTime.UtcNow;

        Contacto? contacto = null;
        try
        {
            // 1. Buscar por correo normalizado (índice UNIQUE → O(log n))
            contacto = await _db.Contactos.FirstOrDefaultAsync(c => c.CorreoNormalizado == correoNormalizado);

            // 2. Si no existe, insertar. Si existe, reutilizar.
            if (contacto is null)
            {
                contacto = new Contacto
                {
                    Nombre = req.Nombre.Trim(),
                    Correo = req.Correo.Trim(),
                    CorreoNormalizado = correoNormalizado,
                    Celular = string.IsNullOrWhiteSpace(req.Celular) ? null : req.Celular.Trim(),
                    Ciudad = req.Ciudad,
                    CreadoUtc = ahoraUtc,
                };
                _db.Contactos.Add(contacto);
                await _db.SaveChangesAsync();
            }

            // 3. Por cada canal, insertar Autorizacion si no existe una otorga equivalente reciente
            foreach (var canal in canales)
            {
                var yaOtorgado = await _db.Autorizaciones
                    .Where(a => a.ContactoId == contacto.Id
                             && a.Canal == canal
                             && a.Tipo == "otorga"
                             && a.Campana == req.Campana
                             && a.FechaUtc > ahoraUtc.AddMinutes(-5))
                    .AnyAsync();

                if (!yaOtorgado)
                {
                    _db.Autorizaciones.Add(new Autorizacion
                    {
                        ContactoId = contacto.Id,
                        Canal = canal,
                        Tipo = "otorga",
                        VersionPolitica = req.VersionPolitica,
                        Campana = req.Campana,
                        Origen = "landing",
                        FechaUtc = ahoraUtc,
                    });
                }
            }

            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException sql && (sql.Number == 2627 || sql.Number == 2601))
        {
            // Carrera: otro request insertó el mismo correo entre el SELECT y el INSERT.
            // Recuperamos el contacto existente y reintentamos.
            _db.ChangeTracker.Clear();
            contacto = await _db.Contactos.FirstOrDefaultAsync(c => c.CorreoNormalizado == correoNormalizado);
            if (contacto is null) throw;
        }

        return (new ContactoResponse
        {
            Id = contacto!.Id,
            Mensaje = "¡Gracias! Te has inscrito correctamente."
        }, null);
    }

    public async Task<PaginacionResponse<ContactoAudienciaDto>> ListarAsync(
        string? ciudad, string? canal, string? correo, int? cursor, int pageSize)
    {
        if (pageSize < 1) pageSize = 20;
        if (pageSize > 100) pageSize = 100;

        // 1. Base: contactos
        var q = _db.Contactos.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(ciudad))
            q = q.Where(c => c.Ciudad == ciudad);

        if (!string.IsNullOrWhiteSpace(correo))
        {
            var correoNorm = correo.Trim().ToLowerInvariant();
            q = q.Where(c => c.CorreoNormalizado == correoNorm);
        }

        // Filtro por canal: contactos que tengan autorización vigente en ese canal
        if (!string.IsNullOrWhiteSpace(canal))
        {
            var canalNorm = canal.Trim().ToLowerInvariant();
            q = q.Where(c => c.Autorizaciones
                .GroupBy(a => a.Canal)
                .Where(g => g.Key == canalNorm)
                .Select(g => g.OrderByDescending(a => a.FechaUtc).First().Tipo)
                .FirstOrDefault() == "otorga");
        }

        // 2. Keyset pagination por Id
        if (cursor.HasValue)
            q = q.Where(c => c.Id > cursor.Value);

        var page = await q.OrderBy(c => c.Id).Take(pageSize + 1).ToListAsync();
        var hasMore = page.Count > pageSize;
        if (hasMore) page.RemoveAt(pageSize);

        // 3. Cargar autorizaciones de los contactos de la página
        var ids = page.Select(c => c.Id).ToList();
        var auths = await _db.Autorizaciones
            .AsNoTracking()
            .Where(a => ids.Contains(a.ContactoId))
            .ToListAsync();

        var porContacto = auths.GroupBy(a => a.ContactoId).ToDictionary(g => g.Key, g => g.ToList());

        // 4. Armar DTOs con enmascaramiento
        var items = page.Select(c =>
        {
            var authsC = porContacto.GetValueOrDefault(c.Id) ?? new List<Autorizacion>();
            var vigentes = authsC
                .GroupBy(a => a.Canal)
                .Where(g => g.OrderByDescending(a => a.FechaUtc).First().Tipo == "otorga")
                .Select(g => g.Key)
                .ToList();
            var ultima = authsC.Count > 0 ? authsC.Max(a => a.FechaUtc) : c.CreadoUtc;

            return new ContactoAudienciaDto
            {
                Id = c.Id,
                Nombre = c.Nombre,
                Ciudad = c.Ciudad,
                CorreoEnmascarado = Enmascarador.EnmascararCorreo(c.Correo),
                CelularEnmascarado = Enmascarador.EnmascararCelular(c.Celular),
                CanalesVigentes = vigentes,
                UltimaAutorizacionUtc = ultima,
            };
        }).ToList();

        // 5. Si hay filtro por canal, excluir los que no tengan ese canal vigente (doble chequeo en memoria)
        if (!string.IsNullOrWhiteSpace(canal))
        {
            var canalNorm = canal.Trim().ToLowerInvariant();
            items = items.Where(i => i.CanalesVigentes.Contains(canalNorm)).ToList();
        }

        return new PaginacionResponse<ContactoAudienciaDto>
        {
            Items = items,
            PageSize = pageSize,
            NextCursor = hasMore ? page[^1].Id : null,
            HasMore = hasMore,
        };
    }

    private static Dictionary<string, string[]> Validar(CrearContactoRequest req)
    {
        var errores = new Dictionary<string, List<string>>();

        if (string.IsNullOrWhiteSpace(req.Nombre) || req.Nombre.Trim().Length < 2 || req.Nombre.Trim().Length > 80)
            AddError(errores, "nombre", "Debe tener entre 2 y 80 caracteres.");

        if (string.IsNullOrWhiteSpace(req.Correo) || req.Correo.Length > 254 || !req.Correo.Contains('@') || req.Correo.StartsWith('@') || req.Correo.EndsWith('@'))
            AddError(errores, "correo", "Correo inválido.");

        if (!CiudadesValidas.Contains(req.Ciudad))
            AddError(errores, "ciudad", "Ciudad no válida.");

        if (!CampanasActivas.Contains(req.Campana))
            AddError(errores, "campana", "Campaña no activa.");

        if (req.VersionPolitica != VersionPoliticaVigente)
            AddError(errores, "versionPolitica", "La versión de la política no está vigente.");

        if (req.Canales is null || req.Canales.Count == 0)
            AddError(errores, "canales", "Debe autorizar al menos un canal.");
        else
        {
            var desconocidos = req.Canales.Where(c => !CanalesValidos.Contains(c.Trim().ToLowerInvariant())).ToList();
            if (desconocidos.Count > 0)
                AddError(errores, "canales", $"Canal no permitido: {string.Join(", ", desconocidos)}");
        }

        // Celular obligatorio si autoriza WhatsApp
        var autorizaWhats = req.Canales?.Any(c => c.Trim().ToLowerInvariant() == "whatsapp") == true;
        if (autorizaWhats)
        {
            if (string.IsNullOrWhiteSpace(req.Celular) || req.Celular.Length != 10 || !req.Celular.StartsWith("3") || !req.Celular.All(char.IsDigit))
                AddError(errores, "celular", "Celular obligatorio (10 dígitos, empieza por 3) si autoriza WhatsApp.");
        }
        else if (!string.IsNullOrWhiteSpace(req.Celular))
        {
            if (req.Celular.Length != 10 || !req.Celular.StartsWith("3") || !req.Celular.All(char.IsDigit))
                AddError(errores, "celular", "Celular inválido (10 dígitos, empieza por 3).");
        }

        return errores.ToDictionary(kv => kv.Key, kv => kv.Value.ToArray());
    }

    private static void AddError(Dictionary<string, List<string>> errores, string campo, string msg)
    {
        if (!errores.ContainsKey(campo)) errores[campo] = new List<string>();
        errores[campo].Add(msg);
    }
}