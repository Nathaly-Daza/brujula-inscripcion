using Brujula.Api.Data;
using Brujula.Api.Dtos;
using Brujula.Api.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Brujula.Api.Services;

public class ContactoService : IContactoService
{
    private readonly BrujulaDbContext _db;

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
        var celular = string.IsNullOrWhiteSpace(req.Celular) ? null : req.Celular.Trim();

        // Reintento: si colisión UNIQUE, la BD rechaza el INSERT; recargamos el contacto
        // existente y agregamos las autorizaciones faltantes (corrige el bug del catch).
        for (int intento = 0; intento < 2; intento++)
        {
            try
            {
                var contacto = await _db.Contactos
                    .Include(c => c.Autorizaciones)
                    .FirstOrDefaultAsync(c => c.CorreoNormalizado == correoNormalizado);

                if (contacto is null)
                {
                    contacto = new Contacto
                    {
                        Nombre = req.Nombre.Trim(),
                        Correo = req.Correo.Trim(),
                        CorreoNormalizado = correoNormalizado,
                        Celular = celular,
                        Ciudad = req.Ciudad,
                        CreadoUtc = ahoraUtc,
                    };
                    _db.Contactos.Add(contacto);
                }
                else if (celular is not null && contacto.Celular != celular)
                {
                    contacto.Celular = celular;
                }

                // Determinar el último evento por canal para este contacto
                // Solo si el ÚLTIMO evento del canal es "otorga" en la MISMA campaña, se omite nueva autorización.
                // Si el último fue "revoca" (o no hay eventos), hay que insertar nueva autorización.
                var ultimoPorCanal = contacto.Autorizaciones
                    .GroupBy(a => a.Canal)
                    .ToDictionary(
                        g => g.Key,
                        g => g.OrderByDescending(a => a.FechaUtc).ThenByDescending(a => a.Id).First()
                    );

                foreach (var canal in canales)
                {
                    var ultimo = ultimoPorCanal.GetValueOrDefault(canal);
                    var yaOtorgadoEnEstaCampana = ultimo is not null
                        && ultimo.Tipo == "otorga"
                        && ultimo.Campana == req.Campana;

                    if (!yaOtorgadoEnEstaCampana)
                    {
                        contacto.Autorizaciones.Add(new Autorizacion
                        {
                            Canal = canal,
                            Tipo = "otorga",
                            VersionPolitica = req.VersionPolitica,
                            Campana = req.Campana,
                            Origen = "landing",
                            FechaUtc = ahoraUtc,
                        });
                    }
                }

                // Un solo SaveChanges = una transacción implícita para contacto + autorizaciones
                await _db.SaveChangesAsync();

                return (new ContactoResponse
                {
                    Id = contacto.Id,
                    Mensaje = "¡Gracias! Te has inscrito correctamente."
                }, null);
            }
            catch (DbUpdateException ex) when (
                ex.InnerException is SqlException sql && (sql.Number == 2627 || sql.Number == 2601))
            {
                // Carrera UNIQUE: otro request insertó el correo entre SELECT e INSERT.
                // Limpiar tracker y reintentar: ahora encuentra el contacto y agrega autorizaciones.
                _db.ChangeTracker.Clear();
                if (intento == 1) throw;
            }
        }

        throw new InvalidOperationException("No se pudo completar el registro tras reintentos.");
    }

    public async Task<PaginacionResponse<ContactoAudienciaDto>> ListarAsync(
        string? ciudad, string? canal, string? correo, int? cursor, int pageSize)
    {
        if (pageSize < 1) pageSize = 20;
        if (pageSize > 100) pageSize = 100;

        var q = _db.Contactos.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(ciudad))
            q = q.Where(c => c.Ciudad == ciudad);

        if (!string.IsNullOrWhiteSpace(correo))
        {
            var correoNorm = correo.Trim().ToLowerInvariant();
            q = q.Where(c => c.CorreoNormalizado == correoNorm);
        }

        // Filtro por canal vigente: selecciona IDs cuyo ÚLTIMO evento del canal sea "otorga".
        // (Se evalúa en BD; el desempate por Id hace determinista el orden.)
        if (!string.IsNullOrWhiteSpace(canal))
        {
            var canalNorm = canal.Trim().ToLowerInvariant();
            // Subconsulta correlacionada: EF Core traduce a OUTER APPLY en SQL.
            // No trae IDs a memoria. Filtra por el ÚLTIMO evento del canal = "otorga".
            q = q.Where(c => _db.Autorizaciones
                .Where(a => a.ContactoId == c.Id && a.Canal == canalNorm)
                .OrderByDescending(a => a.FechaUtc)
                .ThenByDescending(a => a.Id)
                .Select(a => a.Tipo)
                .FirstOrDefault() == "otorga");
        }

        if (cursor.HasValue)
            q = q.Where(c => c.Id > cursor.Value);

        var page = await q.OrderBy(c => c.Id).Take(pageSize + 1).ToListAsync();
        var hasMore = page.Count > pageSize;
        if (hasMore) page.RemoveAt(pageSize);

        var ids = page.Select(c => c.Id).ToList();
        var auths = await _db.Autorizaciones
            .AsNoTracking()
            .Where(a => ids.Contains(a.ContactoId))
            .ToListAsync();

        var porContacto = auths.GroupBy(a => a.ContactoId).ToDictionary(g => g.Key, g => g.ToList());

        var items = page.Select(c =>
        {
            var authsC = porContacto.GetValueOrDefault(c.Id) ?? new List<Autorizacion>();
            var vigentes = authsC
                .GroupBy(a => a.Canal)
                .Where(g => g.OrderByDescending(a => a.FechaUtc).ThenByDescending(a => a.Id).First().Tipo == "otorga")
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

        var correoTrim = req.Correo?.Trim() ?? string.Empty;
        var emailRegex = new System.Text.RegularExpressions.Regex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$");
        if (correoTrim.Length < 5 || correoTrim.Length > 254 || !emailRegex.IsMatch(correoTrim))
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