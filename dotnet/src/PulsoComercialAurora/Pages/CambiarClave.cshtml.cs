using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using PulsoComercialAurora.Datos;
using PulsoComercialAurora.Servicios;

namespace PulsoComercialAurora.Pages;

public class CambiarClaveModel(UserManager<Usuario> usuarios, SignInManager<Usuario> acceso) : PaginaBase
{
    public void OnGet() { }

    public async Task<IActionResult> OnPostAsync(string? actual, string? nueva)
    {
        var resultado = await usuarios.ChangePasswordAsync(Usuario, actual ?? "", nueva ?? "");
        if (!resultado.Succeeded) return Error(Errores.Traducir(resultado));
        await acceso.RefreshSignInAsync(Usuario);
        return Ok("Contraseña actualizada.");
    }
}
