using PulsoComercialAurora.Datos;
using PulsoComercialAurora.Servicios;

namespace PulsoComercialAurora.Pages.Vendedor;

public abstract class PaginaVendedor : PaginaBase
{
    protected override string? RolRequerido => Roles.Vendedor;
}
