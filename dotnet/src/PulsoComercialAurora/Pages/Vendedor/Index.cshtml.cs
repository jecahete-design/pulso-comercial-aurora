using PulsoComercialAurora.Motor;

namespace PulsoComercialAurora.Pages.Vendedor;

public class IndexModel : PaginaVendedor
{
    public VistaPulso Vista { get; private set; } = null!;
    public string Moneda { get; private set; } = "USD";

    public async Task OnGetAsync()
    {
        Moneda = (await Pulso.ConfiguracionAsync()).Moneda;
        Vista = await Pulso.CargarVistaAsync(Usuario.Id, await Pulso.PeriodoActualAsync());
    }
}
