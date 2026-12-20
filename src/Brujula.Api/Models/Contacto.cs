namespace Brujula.Api.Models;

public class Contacto
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Correo { get; set; } = string.Empty;            // correo original (para mostrar en la pantalla de auditoría si se requiere)
    public string CorreoNormalizado { get; set; } = string.Empty; // minúsculas sin espacios: la columna que tiene el UNIQUE
    public string? Celular { get; set; }
    public string Ciudad { get; set; } = string.Empty;
    public DateTime CreadoUtc { get; set; }

    public ICollection<Autorizacion> Autorizaciones { get; set; } = new List<Autorizacion>();
}