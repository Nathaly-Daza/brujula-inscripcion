namespace Brujula.Api.Services;

public static class Enmascarador
{
    public static string EnmascararCorreo(string correo)
    {
        if (string.IsNullOrWhiteSpace(correo)) return string.Empty;
        var at = correo.IndexOf('@');
        if (at <= 0) return correo;
        var usuario = correo[..at];
        var dominio = correo[at..];
        if (usuario.Length <= 2) return usuario + "xxx" + dominio;
        return usuario[0] + "xxxx" + usuario[^1] + dominio;
    }

    public static string? EnmascararCelular(string? celular)
    {
        if (string.IsNullOrWhiteSpace(celular)) return null;
        if (celular.Length < 6) return "xxxx";
        return celular[..3] + "xxxx" + celular[^3..];
    }
}