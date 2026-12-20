using Brujula.Api.Dtos;

namespace Brujula.Api.Services;

public interface IContactoService
{
    Task<(ContactoResponse? ok, Dictionary<string, string[]>? errores)> CrearAsync(CrearContactoRequest req);
    Task<PaginacionResponse<ContactoAudienciaDto>> ListarAsync(string? ciudad, string? canal, string? correo, int? cursor, int pageSize);
}