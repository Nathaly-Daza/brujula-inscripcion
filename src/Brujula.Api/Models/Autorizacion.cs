namespace Brujula.Api.Models;

public class Autorizacion
{
    public int Id { get; set; }
    public int ContactoId { get; set; }
    public Contacto Contacto { get; set; } = null!;

    public string Canal { get; set; } = string.Empty;          // "correo" | "whatsapp"
    public string Tipo { get; set; } = string.Empty;           // "otorga" | "revoca"
    public string VersionPolitica { get; set; } = string.Empty;
    public string? Campana { get; set; }                        // null cuando es revoca
    public string Origen { get; set; } = string.Empty;          // "landing" | "linea_servicio"
    public DateTime FechaUtc { get; set; }
}