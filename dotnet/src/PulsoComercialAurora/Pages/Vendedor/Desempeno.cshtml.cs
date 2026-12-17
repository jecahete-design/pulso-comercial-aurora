using PulsoComercialAurora.Motor;

namespace PulsoComercialAurora.Pages.Vendedor;

public class DesempenoModel : PaginaVendedor
{
    public VistaPulso Vista { get; private set; } = null!;
    public Periodo Actual { get; private set; }
    public string Moneda { get; private set; } = "USD";

    public async Task OnGetAsync(string? periodo)
    {
        Moneda = (await Pulso.ConfiguracionAsync()).Moneda;
        Actual = await Pulso.PeriodoActualAsync();
        Vista = await Pulso.CargarVistaAsync(Usuario.Id, Fechas.LeerPeriodo(periodo, Actual));
    }
}
