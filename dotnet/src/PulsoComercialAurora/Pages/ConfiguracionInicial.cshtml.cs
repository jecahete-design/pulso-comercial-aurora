using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using PulsoComercialAurora.Datos;
using PulsoComercialAurora.Servicios;

namespace PulsoComercialAurora.Pages;

// Primer arranque: solo funciona mientras la tabla de usuarios esté vacía.
public class ConfiguracionInicialModel(PulsoDbContext db, UserManager<Usuario> usuarios, SignInManager<Usuario> acceso) : PageModel
{
    public string? Nombre { get; set; }
    public string? Correo { get; set; }
    public string? Mensaje { get; set; }

    public async Task<IActionResult> OnGetAsync() =>
        await db.Users.AnyAsync() ? Redirect("/") : Page();

    public async Task<IActionResult> OnPostAsync(string? nombre, string? correo, string? clave)
    {
        if (await db.Users.AnyAsync()) return Redirect("/");
        Nombre = nombre?.Trim();
        Correo = correo?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(Nombre) || string.IsNullOrEmpty(Correo))
        {
            Mensaje = "Escribe el nombre y el correo.";
            return Page();
        }
        var gerente = new Usuario { Nombre = Nombre, Email = Correo, UserName = Correo, Rol = Roles.Gerente, EmailConfirmed = true };
        var resultado = await usuarios.CreateAsync(gerente, clave ?? "");
        if (!resultado.Succeeded)
        {
            Mensaje = Errores.Traducir(resultado);
            return Page();
        }
        await acceso.SignInAsync(gerente, isPersistent: false);
        return Redirect("/gerente");
    }
}
