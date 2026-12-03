using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using PulsoComercialAurora.Datos;

namespace PulsoComercialAurora.Pages;

public class SalirModel(SignInManager<Usuario> acceso) : PageModel
{
    public IActionResult OnGet() => Redirect("/");

    public async Task<IActionResult> OnPostAsync()
    {
        await acceso.SignOutAsync();
        return Redirect("/login");
    }
}
