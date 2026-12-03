using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PulsoComercialAurora.Datos;
using PulsoComercialAurora.Motor;

namespace PulsoComercialAurora.Pages.Vendedor;

public class VentasModel : PaginaVendedor
{
    public DateOnly Hoy { get; private set; }
    public List<Producto> Productos { get; private set; } = [];
    public VistaPulso Vista { get; private set; } = null!;
    public string Moneda { get; private set; } = "USD";

    public async Task OnGetAsync()
    {
        Moneda = (await Pulso.ConfiguracionAsync()).Moneda;
        Hoy = await Pulso.HoyAsync();
        Productos = await Db.Productos.AsNoTracking().Where(p => p.Activo).OrderBy(p => p.Nombre).ToListAsync();
        Vista = await Pulso.CargarVistaAsync(Usuario.Id, Fechas.PeriodoDe(Hoy));
    }

    public async Task<IActionResult> OnPostRegistrarAsync()
    {
        var hoy = await Pulso.HoyAsync();
        var cliente = Campo("cliente");
        var notas = Campo("notas");
        if (!Fechas.EsFecha(Campo("fecha"), out var fecha)) return Error("Elige una fecha válida.");
        if (fecha > hoy) return Error("No puedes registrar ventas con fecha futura.");
        if (cliente == "") return Error("Escribe el nombre del cliente.");
        if (cliente.Length > 160) return Error("El nombre del cliente es demasiado largo.");
        if (!Guid.TryParse(Campo("producto"), out var productoId)) return Error("Elige un producto.");
        if (!decimal.TryParse(Campo("monto"), NumberStyles.Number, CultureInfo.InvariantCulture, out var monto) || monto <= 0)
            return Error("El monto debe ser mayor que cero.");
        if (notas.Length > 500) return Error("La nota admite hasta 500 caracteres.");
        // Solo se puede vender un producto activo del catálogo.
        if (!await Db.Productos.AnyAsync(p => p.Id == productoId && p.Activo))
            return Error("Ese producto ya no está disponible.");

        Db.Ventas.Add(new Venta
        {
            VendedorId = Usuario.Id,
            Fecha = fecha,
            Cliente = cliente,
            ProductoId = productoId,
            Monto = Math.Round(monto, 2),
            Notas = notas == "" ? null : notas,
        });
        await Db.SaveChangesAsync();
        return Ok("Venta registrada.");
    }

    // Solo ventas propias y del mes en curso.
    public async Task<IActionResult> OnPostEliminarAsync(Guid id)
    {
        var periodo = await Pulso.PeriodoActualAsync();
        var (desde, hasta) = (Fechas.InicioMes(periodo), Fechas.FinMes(periodo));
        var venta = await Db.Ventas.FirstOrDefaultAsync(v =>
            v.Id == id && v.VendedorId == Usuario.Id && v.Fecha >= desde && v.Fecha <= hasta);
        if (venta is null) return Error("Esa venta ya no se puede eliminar.");
        Db.Ventas.Remove(venta);
        await Db.SaveChangesAsync();
        return Ok("Venta eliminada.");
    }
}
