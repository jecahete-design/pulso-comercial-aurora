using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using PulsoComercialAurora.Datos;
using PulsoComercialAurora.Servicios;

namespace PulsoComercialAurora.Pages;

// La raíz envía a cada quien a su inicio. Si todavía no existe ningún usuario,
// lleva a crear al primer gerente.
public class IndexModel(PulsoDbContext db) : PageModel
{
    public async Task<IActionResult> OnGetAsync()
    {
        if (await Arranque.FaltaGerenteAsync(db)) return Redirect("/configuracioninicial");
        if (User.Identity?.IsAuthenticated != true) return Redirect("/login");
        var usuario = await db.Users.FindAsync(Guid.Parse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)!.Value));
        return Redirect(usuario is { Activo: true } ? PaginaBase.RutaInicio(usuario.Rol) : "/login");
    }
}
