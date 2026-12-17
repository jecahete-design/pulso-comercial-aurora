using PulsoComercialAurora.Datos;
using PulsoComercialAurora.Servicios;

namespace PulsoComercialAurora.Pages.Gerente;

public abstract class PaginaGerente : PaginaBase
{
    protected override string? RolRequerido => Roles.Gerente;
}
