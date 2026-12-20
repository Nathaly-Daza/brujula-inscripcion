namespace Brujula.Api.Dtos;

public class CrearContactoRequest
{
    public string Nombre { get; set; } = string.Empty;
    public string Correo { get; set; } = string.Empty;
    public string? Celular { get; set; }
    public string Ciudad { get; set; } = string.Empty;
    public string Campana { get; set; } = string.Empty;
    public string VersionPolitica { get; set; } = string.Empty;
    public List<string> Canales { get; set; } = new();
}