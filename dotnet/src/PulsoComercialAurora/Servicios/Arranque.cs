using Microsoft.EntityFrameworkCore;
using PulsoComercialAurora.Datos;

namespace PulsoComercialAurora.Servicios;

public static class Arranque
{
    // La pantalla de primer arranque está disponible mientras ningún gerente
    // tenga contraseña: base vacía, o recién importada desde
    // Supabase (los usuarios importados llegan sin contraseña).
    public static async Task<bool> FaltaGerenteAsync(PulsoDbContext db) =>
        !await db.Users.AnyAsync(u => u.Rol == Roles.Gerente && u.PasswordHash != null);
}
