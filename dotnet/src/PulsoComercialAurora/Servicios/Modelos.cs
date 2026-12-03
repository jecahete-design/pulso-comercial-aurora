using PulsoComercialAurora.Motor;

namespace PulsoComercialAurora.Servicios;

// Modelos de las vistas parciales compartidas.
public sealed record ModeloResultados(PulsoResultados R, string Moneda, string TituloMeta = "Meta mensual", string TituloVendido = "Vendido");

public sealed record ModeloVista(VistaPulso Vista, string Moneda);

public sealed record ModeloEquipo(IReadOnlyList<FilaEquipo> Filas, string Moneda, Periodo Periodo);
