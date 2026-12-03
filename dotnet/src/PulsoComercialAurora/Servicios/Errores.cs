using Microsoft.AspNetCore.Identity;

namespace PulsoComercialAurora.Servicios;

// Mensajes de ASP.NET Core Identity en español.
public static class Errores
{
    public static string Traducir(IdentityResult resultado)
    {
        var codigos = resultado.Errors.Select(e => e.Code).ToList();
        if (codigos.Any(c => c is "DuplicateEmail" or "DuplicateUserName")) return "Ya existe un usuario con ese correo.";
        if (codigos.Contains("PasswordMismatch")) return "La contraseña actual no es correcta.";
        if (codigos.Contains("PasswordTooShort")) return "La contraseña debe tener al menos 8 caracteres.";
        if (codigos.Any(c => c is "InvalidEmail" or "InvalidUserName")) return "El correo no es válido.";
        return "No se pudo guardar. Revisa los datos e inténtalo de nuevo.";
    }
}
