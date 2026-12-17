using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PulsoComercialAurora.Datos;

namespace PulsoComercialAurora.Pages.Gerente;

public class ProductosModel : PaginaGerente
{
    public List<Producto> Productos { get; private set; } = [];

    public async Task OnGetAsync() =>
        Productos = await Db.Productos.AsNoTracking().OrderBy(p => p.Nombre).ToListAsync();

    public async Task<IActionResult> OnPostCrearAsync()
    {
        var nombre = Campo("nombre");
        if (nombre == "") return Error("Escribe el nombre del producto.");
        if (await Db.Productos.AnyAsync(p => p.Nombre == nombre)) return Error("Ya existe un producto con ese nombre.");
        Db.Productos.Add(new Producto { Nombre = nombre });
        await Db.SaveChangesAsync();
        return Ok("Producto creado.");
    }

    public async Task<IActionResult> OnPostRenombrarAsync(Guid id)
    {
        var nombre = Campo("nombre");
        if (nombre == "") return Error("Escribe el nombre del producto.");
        if (await Db.Productos.AnyAsync(p => p.Nombre == nombre && p.Id != id)) return Error("Ya existe un producto con ese nombre.");
        var producto = await Db.Productos.FindAsync(id);
        if (producto is null) return Error("Ese producto ya no existe.");
        producto.Nombre = nombre;
        await Db.SaveChangesAsync();
        return Ok("Guardado.");
    }

    public async Task<IActionResult> OnPostEstadoAsync(Guid id, bool activo)
    {
        var producto = await Db.Productos.FindAsync(id);
        if (producto is null) return Error("Ese producto ya no existe.");
        producto.Activo = activo;
        await Db.SaveChangesAsync();
        return Ok(activo ? "Producto activado." : "Producto desactivado.");
    }
}
