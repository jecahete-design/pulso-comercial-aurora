using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PulsoComercialAurora.Datos;
using PulsoComercialAurora.Servicios;

namespace PulsoComercialAurora.Pages.Gerente;

// El gerente crea las cuentas con una contraseña temporal; cada persona puede
// cambiarla después desde su nombre, arriba a la derecha.
public class UsuariosModel(UserManager<Usuario> usuarios) : PaginaGerente
{
    public List<Usuario> Usuarios { get; private set; } = [];

    public async Task OnGetAsync() =>
        Usuarios = await Db.Users.AsNoTracking().OrderBy(u => u.Rol).ThenBy(u => u.Nombre).ToListAsync();

    public async Task<IActionResult> OnPostCrearAsync()
    {
        var nombre = Campo("nombre");
        var correo = Campo("correo").ToLowerInvariant();
        var rol = Campo("rol") == Roles.Gerente ? Roles.Gerente : Roles.Vendedor;
        if (nombre == "" || correo == "") return Error("Escribe el nombre y el correo.");
        var nuevo = new Usuario { Nombre = nombre, Email = correo, UserName = correo, Rol = rol, EmailConfirmed = true };
        var resultado = await usuarios.CreateAsync(nuevo, Request.Form["clave"].ToString());
        return resultado.Succeeded ? Ok("Usuario creado.") : Error(Errores.Traducir(resultado));
    }

    public async Task<IActionResult> OnPostRenombrarAsync(Guid id)
    {
        var nombre = Campo("nombre");
        if (nombre == "") return Error("Escribe el nombre.");
        var usuario = await Db.Users.FindAsync(id);
        if (usuario is null) return Error("Ese usuario ya no existe.");
        usuario.Nombre = nombre;
        await Db.SaveChangesAsync();
        return Ok("Guardado.");
    }

    public async Task<IActionResult> OnPostEstadoAsync(Guid id, bool activo)
    {
        // Un gerente no puede desactivarse a sí mismo y quedar sin acceso.
        if (id == Usuario.Id) return Error("No puedes desactivar tu propio usuario.");
        var usuario = await usuarios.FindByIdAsync(id.ToString());
        if (usuario is null) return Error("Ese usuario ya no existe.");
        usuario.Activo = activo;
        await usuarios.UpdateAsync(usuario);
        // Cierra sus sesiones abiertas.
        await usuarios.UpdateSecurityStampAsync(usuario);
        return Ok(activo ? "Usuario activado." : "Usuario desactivado.");
    }

    public async Task<IActionResult> OnPostClaveAsync(Guid id)
    {
        if (id == Usuario.Id) return Error("Cambia tu propia contraseña desde tu nombre, arriba a la derecha.");
        var usuario = await usuarios.FindByIdAsync(id.ToString());
        if (usuario is null) return Error("Ese usuario ya no existe.");
        var token = await usuarios.GeneratePasswordResetTokenAsync(usuario);
        var resultado = await usuarios.ResetPasswordAsync(usuario, token, Request.Form["clave"].ToString());
        if (!resultado.Succeeded) return Error(Errores.Traducir(resultado));
        await usuarios.SetLockoutEndDateAsync(usuario, null);
        return Ok($"Contraseña temporal asignada a {usuario.Nombre}.");
    }
}
