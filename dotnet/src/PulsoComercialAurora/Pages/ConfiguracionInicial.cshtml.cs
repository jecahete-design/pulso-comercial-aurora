using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using PulsoComercialAurora.Datos;
using PulsoComercialAurora.Servicios;

namespace PulsoComercialAurora.Pages;

// Primer arranque: crea la cuenta del gerente. Solo funciona mientras ningún
// gerente tenga contraseña. Si los datos se importaron desde Supabase y el
// correo ya existe como gerente, le asigna la contraseña a esa cuenta.
public class ConfiguracionInicialModel(PulsoDbContext db, UserManager<Usuario> usuarios, SignInManager<Usuario> acceso) : PageModel
{
    public string? Nombre { get; set; }
    public string? Correo { get; set; }
    public string? Mensaje { get; set; }
    public bool HayImportados { get; set; }

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await Arranque.FaltaGerenteAsync(db)) return RedirectToPage("/Index");
        HayImportados = await db.Users.AnyAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(string? nombre, string? correo, string? clave)
    {
        if (!await Arranque.FaltaGerenteAsync(db)) return RedirectToPage("/Index");
        HayImportados = await db.Users.AnyAsync();
        Nombre = nombre?.Trim();
        Correo = correo?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(Nombre) || string.IsNullOrEmpty(Correo))
        {
            Mensaje = "Escribe el nombre y el correo.";
            return Page();
        }

        IdentityResult resultado;
        var gerente = await usuarios.FindByEmailAsync(Correo);
        if (gerente is null)
        {
            gerente = new Usuario { Nombre = Nombre, Email = Correo, UserName = Correo, Rol = Roles.Gerente, EmailConfirmed = true };
            resultado = await usuarios.CreateAsync(gerente, clave ?? "");
        }
        else if (gerente.Rol != Roles.Gerente)
        {
            Mensaje = "Ese correo pertenece a un Desarrollador de Negocios importado. Usa el correo del gerente.";
            return Page();
        }
        else
        {
            // Cuenta de gerente importada sin contraseña.
            gerente.Nombre = Nombre;
            gerente.Activo = true;
            resultado = await usuarios.AddPasswordAsync(gerente, clave ?? "");
            if (resultado.Succeeded) resultado = await usuarios.UpdateAsync(gerente);
        }
        if (!resultado.Succeeded)
        {
            Mensaje = Errores.Traducir(resultado);
            return Page();
        }
        await acceso.SignInAsync(gerente, isPersistent: false);
        return RedirectToPage("/Gerente/Index");
    }
}
