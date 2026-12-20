namespace Brujula.Api.Dtos;

public class ContactoAudienciaDto
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Ciudad { get; set; } = string.Empty;
    public string CorreoEnmascarado { get; set; } = string.Empty;
    public string? CelularEnmascarado { get; set; }
    public List<string> CanalesVigentes { get; set; } = new();
    public DateTime UltimaAutorizacionUtc { get; set; }
}