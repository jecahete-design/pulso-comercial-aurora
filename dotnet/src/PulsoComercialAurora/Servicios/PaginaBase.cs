using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.RazorPages;
using PulsoComercialAurora.Datos;

namespace PulsoComercialAurora.Servicios;

// Base de las páginas con sesión. En cada petición vuelve a leer al usuario de
// la base: si lo desactivaron o le cambiaron el rol, lo nota de inmediato.
// Reemplaza a los permisos por fila de Supabase junto con los filtros por
// VendedorId de cada página.
public abstract class PaginaBase : PageModel
{
    // null: cualquier usuario con sesión.
    protected virtual string? RolRequerido => null;

    public Usuario Usuario { get; private set; } = null!;

    protected PulsoDbContext Db => HttpContext.RequestServices.GetRequiredService<PulsoDbContext>();
    protected ServicioPulso Pulso => HttpContext.RequestServices.GetRequiredService<ServicioPulso>();

    public static string PaginaInicio(string rol) => rol == Roles.Gerente ? "/Gerente/Index" : "/Vendedor/Index";

    public override async Task OnPageHandlerExecutionAsync(
        PageHandlerExecutingContext contexto, PageHandlerExecutionDelegate siguiente)
    {
        var id = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var usuario = Guid.TryParse(id, out var guid) ? await Db.Users.FindAsync(guid) : null;
        if (usuario is null || !usuario.Activo)
        {
            await HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
            contexto.Result = RedirectToPage("/Login");
            return;
        }
        if (RolRequerido is not null && usuario.Rol != RolRequerido)
        {
            contexto.Result = RedirectToPage(PaginaInicio(usuario.Rol));
            return;
        }
        Usuario = usuario;
        ViewData["Usuario"] = usuario;
        await siguiente();
    }

    // Mensajes que sobreviven a la redirección después de guardar.
    protected IActionResult Ok(string mensaje, object? valoresRuta = null, string? fragmento = null)
    {
        TempData["ok"] = mensaje;
        return RedirectToPage(pageName: null, pageHandler: null, routeValues: valoresRuta, fragment: fragmento);
    }

    protected IActionResult Error(string mensaje, object? valoresRuta = null, string? fragmento = null)
    {
        TempData["error"] = mensaje;
        return RedirectToPage(pageName: null, pageHandler: null, routeValues: valoresRuta, fragment: fragmento);
    }

    protected string Campo(string nombre) => Request.Form[nombre].ToString().Trim();

    // Vacío → null; no válido → false en el resultado.
    protected (bool Valido, int? Valor) EnteroPositivoOpcional(string nombre)
    {
        var texto = Campo(nombre);
        if (texto == "") return (true, null);
        return int.TryParse(texto, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) && n > 0
            ? (true, n) : (false, null);
    }

    protected (bool Valido, decimal? Valor) MontoOpcional(string nombre)
    {
        var texto = Campo(nombre);
        if (texto == "") return (true, null);
        return decimal.TryParse(texto, NumberStyles.Number, CultureInfo.InvariantCulture, out var n) && n > 0
            ? (true, Math.Round(n, 2)) : (false, null);
    }
}
