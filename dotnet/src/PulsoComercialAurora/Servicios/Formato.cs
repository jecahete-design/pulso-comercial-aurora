using System.Globalization;
using PulsoComercialAurora.Motor;

namespace PulsoComercialAurora.Servicios;

// Formatos que ve el usuario: dinero, porcentajes, meses y estados.
public static class Formato
{
    static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-PA");

    static readonly string[] Meses =
    [
        "enero", "febrero", "marzo", "abril", "mayo", "junio", "julio",
        "agosto", "septiembre", "octubre", "noviembre", "diciembre",
    ];

    static string Simbolo(string moneda) => moneda == "USD" ? "$" : moneda + " ";

    public static string Dinero(decimal monto, string moneda = "USD")
    {
        var texto = Simbolo(moneda) + Math.Abs(monto).ToString("#,##0", Cultura);
        return monto < 0 ? "-" + texto : texto;
    }

    public static string Compacto(decimal valor) =>
        valor >= 1000 ? $"${(valor / 1000).ToString("0.#", Cultura)}K" : $"${valor:0}";

    public static string Porcentaje(double? valor) =>
        valor is null ? "—" : $"{Math.Round(valor.Value, MidpointRounding.AwayFromZero):0}%";

    public static string Entero(int valor) => valor.ToString("#,##0", Cultura);

    public static string NombrePeriodo(Periodo p) => $"{Meses[p.Mes - 1]} de {p.Anio}";

    // 2026-10-05 → "5 oct"
    public static string FechaCorta(DateOnly f) => $"{f.Day} {Meses[f.Month - 1][..3]}";

    public static string TextoEstado(Estado e, string? textoVerde = null) => e switch
    {
        Estado.Verde => textoVerde ?? "En ritmo",
        Estado.Amarillo => "Atención",
        Estado.Rojo => "Brecha",
        Estado.EnCurso => "En curso",
        Estado.SinMeta => "Sin meta",
        _ => "No laboral",
    };

    // Clases de Tailwind para la píldora del semáforo y para las barras.
    public static string FondoEstado(Estado e) => e switch
    {
        Estado.Verde => "bg-emerald-50 text-emerald-800",
        Estado.Amarillo => "bg-amber-50 text-amber-800",
        Estado.Rojo => "bg-red-50 text-red-800",
        Estado.EnCurso => "bg-sky-50 text-sky-800",
        _ => "bg-slate-100 text-slate-600",
    };

    public static string PuntoEstado(Estado e) => e switch
    {
        Estado.Verde => "bg-emerald-500",
        Estado.Amarillo => "bg-amber-400",
        Estado.Rojo => "bg-red-500",
        Estado.EnCurso => "bg-sky-400",
        _ => "bg-slate-300",
    };

    public static string RellenoEstado(Estado e) => e switch
    {
        Estado.Verde => "#10b981",
        Estado.Amarillo => "#fbbf24",
        Estado.Rojo => "#ef4444",
        Estado.EnCurso => "#38bdf8",
        _ => "#cbd5e1",
    };

    // Números en atributos SVG: siempre con punto decimal.
    public static string N(double v) => v.ToString("0.#", CultureInfo.InvariantCulture);
}
