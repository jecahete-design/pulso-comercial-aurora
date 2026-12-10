using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using PulsoComercialAurora.Datos;
using PulsoComercialAurora.Servicios;

namespace PulsoComercialAurora.Pages;

public class LoginModel(PulsoDbContext db, SignInManager<Usuario> acceso, UserManager<Usuario> usuarios) : PageModel
{
    public string? Correo { get; set; }
    public string? Mensaje { get; set; }

    public async Task<IActionResult> OnGetAsync()
    {
        if (await Arranque.FaltaGerenteAsync(db)) return RedirectToPage("/ConfiguracionInicial");
        return User.Identity?.IsAuthenticated == true ? RedirectToPage("/Index") : Page();
    }

    public async Task<IActionResult> OnPostAsync(string? correo, string? clave)
    {
        Correo = correo?.Trim();
        if (string.IsNullOrEmpty(Correo) || string.IsNullOrEmpty(clave))
        {
            Mensaje = "Escribe tu correo y tu contraseña.";
            return Page();
        }
        var usuario = await usuarios.FindByEmailAsync(Correo);
        if (usuario is null)
        {
            Mensaje = "Correo o contraseña incorrectos.";
            return Page();
        }
        if (!usuario.Activo)
        {
            Mensaje = "Tu usuario está desactivado. Consulta con tu gerente.";
            return Page();
        }
        var resultado = await acceso.PasswordSignInAsync(usuario, clave, isPersistent: false, lockoutOnFailure: true);
        if (resultado.IsLockedOut)
        {
            Mensaje = "Demasiados intentos fallidos. Espera 5 minutos e inténtalo de nuevo.";
            return Page();
        }
        if (!resultado.Succeeded)
        {
            Mensaje = "Correo o contraseña incorrectos.";
            return Page();
        }
        return RedirectToPage(PaginaBase.PaginaInicio(usuario.Rol));
    }
}
