using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PulsoComercialAurora.Datos;
using PulsoComercialAurora.Motor;
using PulsoComercialAurora.Servicios;

namespace PulsoComercialAurora.Pages.Gerente.Vendedores;

public class DetalleModel : PaginaGerente
{
    public Usuario Vendedor { get; private set; } = null!;
    public VistaPulso Vista { get; private set; } = null!;
    public Periodo Actual { get; private set; }
    public List<Nota> Notas { get; private set; } = [];
    public List<LineaCliente> Clientes { get; private set; } = [];
    public string Moneda { get; private set; } = "USD";

    public async Task<IActionResult> OnGetAsync(Guid id, string? periodo)
    {
        var vendedor = await Db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id && u.Rol == Roles.Vendedor);
        if (vendedor is null) return NotFound();
        Vendedor = vendedor;
        Moneda = (await Pulso.ConfiguracionAsync()).Moneda;
        Actual = await Pulso.PeriodoActualAsync();
        var p = Fechas.LeerPeriodo(periodo, Actual);
        Vista = await Pulso.CargarVistaAsync(id, p);
        Notas = await Pulso.CargarNotasAsync(id, p);
        Clientes = await Pulso.CargarClientesAsync(id, p);
        return Page();
    }
}
