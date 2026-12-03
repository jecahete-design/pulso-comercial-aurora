using PulsoComercialAurora.Motor;
using PulsoComercialAurora.Servicios;

namespace PulsoComercialAurora.Pages.Gerente;

public class IndexModel : PaginaGerente
{
    public Periodo Periodo { get; private set; }
    public Periodo Actual { get; private set; }
    public List<FilaEquipo> Equipo { get; private set; } = [];
    public string Moneda { get; private set; } = "USD";

    public async Task OnGetAsync(string? periodo)
    {
        Moneda = (await Pulso.ConfiguracionAsync()).Moneda;
        Actual = await Pulso.PeriodoActualAsync();
        Periodo = Fechas.LeerPeriodo(periodo, Actual);
        Equipo = await Pulso.CargarEquipoAsync(Periodo);
    }
}
