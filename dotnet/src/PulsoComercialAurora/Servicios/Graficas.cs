using System.Net;
using System.Text;
using Microsoft.AspNetCore.Html;
using PulsoComercialAurora.Motor;
using static PulsoComercialAurora.Servicios.Formato;

namespace PulsoComercialAurora.Servicios;

// Gráficas en SVG dibujadas en el servidor. Cada día tiene una franja con su
// detalle, que el navegador muestra al pasar el mouse (wwwroot/js/app.js).
public static class Graficas
{
    const int Ancho = 640;
    const string Indigo = "#4f46e5";
    const string Gris = "#64748b";

    static string E(string texto) => WebUtility.HtmlEncode(texto);

    static List<decimal> Marcas(decimal maximo)
    {
        var paso = (decimal)Math.Pow(10, Math.Floor(Math.Log10((double)(maximo <= 0 ? 1 : maximo))));
        var baseMarca = new[] { 1m, 2m, 5m, 10m }.Select(k => k * paso).FirstOrDefault(p => maximo / p <= 4, paso);
        var lista = new List<decimal>();
        for (var v = 0m; v <= maximo; v += baseMarca) lista.Add(v);
        if (lista[^1] < maximo) lista.Add(lista[^1] + baseMarca);
        return lista;
    }

    // Ventas acumuladas del mes frente al avance esperado de la meta.
    public static IHtmlContent Ventas(IReadOnlyList<PuntoVentas> serie, string moneda)
    {
        const int alto = 240, arriba = 16, derecha = 72, abajo = 28, izquierda = 52;
        var reales = serie.Where(p => p.Acumulado is not null).ToList();
        var hayMeta = serie.Any(p => p.Esperado is not null);
        var maximo = Math.Max(1, serie.Max(p => Math.Max(p.Acumulado ?? 0, p.Esperado ?? 0)));
        var marcas = Marcas(maximo);
        var tope = marcas[^1];
        double X(int dia) => izquierda + (double)(dia - 1) / Math.Max(1, serie.Count - 1) * (Ancho - izquierda - derecha);
        double Y(decimal v) => alto - abajo - (double)(v / tope) * (alto - arriba - abajo);
        string Linea(IEnumerable<(int Dia, decimal V)> puntos) =>
            string.Join(" ", puntos.Select((p, i) => $"{(i == 0 ? "M" : "L")}{N(X(p.Dia))},{N(Y(p.V))}"));

        var s = new StringBuilder();
        s.Append("<figure><div class=\"mb-2 flex flex-wrap gap-4 text-xs text-slate-600\">");
        s.Append($"<span class=\"inline-flex items-center gap-1.5\"><svg width=\"18\" height=\"4\" aria-hidden=\"true\"><line x1=\"0\" y1=\"2\" x2=\"18\" y2=\"2\" stroke=\"{Indigo}\" stroke-width=\"2\"/></svg>Vendido acumulado</span>");
        if (hayMeta)
            s.Append($"<span class=\"inline-flex items-center gap-1.5\"><svg width=\"18\" height=\"4\" aria-hidden=\"true\"><line x1=\"0\" y1=\"2\" x2=\"18\" y2=\"2\" stroke=\"{Gris}\" stroke-width=\"2\" stroke-dasharray=\"4 3\"/></svg>Avance esperado</span>");
        s.Append("</div><div class=\"relative grafica\">");
        s.Append($"<svg viewBox=\"0 0 {Ancho} {alto}\" class=\"w-full\" role=\"img\" aria-label=\"Ventas acumuladas del mes frente al avance esperado\">");
        foreach (var v in marcas)
            s.Append($"<line x1=\"{izquierda}\" x2=\"{Ancho - derecha}\" y1=\"{N(Y(v))}\" y2=\"{N(Y(v))}\" stroke=\"#e2e8f0\"/>")
             .Append($"<text x=\"{izquierda - 8}\" y=\"{N(Y(v) + 4)}\" text-anchor=\"end\" font-size=\"11\" fill=\"#64748b\">{E(Compacto(v))}</text>");
        foreach (var p in serie.Where(p => p.Dia == 1 || p.Dia % 5 == 0))
            s.Append($"<text x=\"{N(X(p.Dia))}\" y=\"{alto - 8}\" text-anchor=\"middle\" font-size=\"11\" fill=\"#64748b\">{p.Dia}</text>");
        if (hayMeta)
            s.Append($"<path d=\"{Linea(serie.Select(p => (p.Dia, p.Esperado!.Value)))}\" fill=\"none\" stroke=\"{Gris}\" stroke-width=\"2\" stroke-dasharray=\"5 4\"/>");
        if (reales.Count > 0)
            s.Append($"<path d=\"{Linea(reales.Select(p => (p.Dia, p.Acumulado!.Value)))}\" fill=\"none\" stroke=\"{Indigo}\" stroke-width=\"2\" stroke-linejoin=\"round\"/>");

        var yEsperado = hayMeta ? Y(serie[^1].Esperado!.Value) : 0;
        if (reales.Count > 0)
        {
            var ultimo = reales[^1];
            var yVendido = Y(ultimo.Acumulado!.Value);
            // Si las dos etiquetas finales chocan, se separan verticalmente.
            var desfase = hayMeta && Math.Abs(yVendido - yEsperado) < 14 && ultimo.Dia > serie.Count - 4 ? 16 : 4;
            s.Append($"<circle cx=\"{N(X(ultimo.Dia))}\" cy=\"{N(yVendido)}\" r=\"4\" fill=\"{Indigo}\" stroke=\"#fff\" stroke-width=\"2\"/>")
             .Append($"<text x=\"{N(X(ultimo.Dia) + 8)}\" y=\"{N(yVendido + desfase)}\" font-size=\"11\" font-weight=\"600\" fill=\"#0f172a\">{E(Compacto(ultimo.Acumulado!.Value))}</text>");
        }
        if (hayMeta)
            s.Append($"<text x=\"{N(X(serie[^1].Dia) + 8)}\" y=\"{N(yEsperado + 4)}\" font-size=\"11\" fill=\"#475569\">Meta {E(Compacto(serie[^1].Esperado!.Value))}</text>");

        // Franjas invisibles por día con el detalle para el tooltip.
        var franja = (double)(Ancho - izquierda - derecha) / Math.Max(1, serie.Count - 1);
        foreach (var p in serie)
        {
            var detalle = $"Día {p.Dia}|Vendido: {(p.Acumulado is null ? "—" : Dinero(p.Acumulado.Value, moneda))}"
                + (p.Esperado is null ? "" : $"|Esperado: {Dinero(p.Esperado.Value, moneda)}");
            s.Append($"<rect x=\"{N(X(p.Dia) - franja / 2)}\" y=\"{arriba}\" width=\"{N(franja)}\" height=\"{alto - arriba - abajo}\" fill=\"transparent\" data-guia=\"{N(X(p.Dia))}\" data-detalle=\"{E(detalle)}\"/>");
        }
        s.Append($"<line class=\"guia\" x1=\"0\" x2=\"0\" y1=\"{arriba}\" y2=\"{alto - abajo}\" stroke=\"#94a3b8\" visibility=\"hidden\"/>");
        s.Append("</svg><div class=\"tooltip pointer-events-none absolute top-0 hidden rounded-lg border border-slate-200 bg-white px-3 py-2 text-xs shadow-md\"></div></div></figure>");
        return new HtmlString(s.ToString());
    }

    // Cumplimiento diario de actividad (promedio de las actividades con meta).
    public static IHtmlContent Actividad(IReadOnlyList<PulsoDia> dias)
    {
        const int alto = 180, arriba = 12, derecha = 12, abajo = 28, izquierda = 40;
        var paso = (double)(Ancho - izquierda - derecha) / 31;
        double Y(double v) => alto - abajo - Math.Min(v, 100) / 100 * (alto - arriba - abajo);

        var s = new StringBuilder();
        s.Append("<figure><div class=\"mb-2 flex flex-wrap gap-4 text-xs text-slate-600\">");
        foreach (var e in dias.Select(d => d.Estado).Distinct())
            s.Append($"<span class=\"inline-flex items-center gap-1.5\"><span class=\"h-2.5 w-2.5 rounded-sm\" style=\"background:{RellenoEstado(e)}\" aria-hidden=\"true\"></span>{E(TextoEstado(e, "Meta cumplida"))}</span>");
        s.Append("</div><div class=\"relative grafica\">");
        s.Append($"<svg viewBox=\"0 0 {Ancho} {alto}\" class=\"w-full\" role=\"img\" aria-label=\"Cumplimiento diario de actividad del mes\">");
        foreach (var v in new[] { 0, 50, 100 })
            s.Append($"<line x1=\"{izquierda}\" x2=\"{Ancho - derecha}\" y1=\"{N(Y(v))}\" y2=\"{N(Y(v))}\" stroke=\"#e2e8f0\"/>")
             .Append($"<text x=\"{izquierda - 8}\" y=\"{N(Y(v) + 4)}\" text-anchor=\"end\" font-size=\"11\" fill=\"#64748b\">{v}%</text>");
        for (var i = 0; i < dias.Count; i++)
        {
            var d = dias[i];
            var n = i + 1;
            var altura = Math.Max(2, Y(0) - Y(d.Cumplimiento ?? 0));
            var x = izquierda + i * paso;
            s.Append($"<rect x=\"{N(x + 1)}\" y=\"{N(Y(0) - altura)}\" width=\"{N(paso - 2)}\" height=\"{N(altura)}\" rx=\"3\" fill=\"{RellenoEstado(d.Estado)}\"/>");
            if (n == 1 || n % 5 == 0)
                s.Append($"<text x=\"{N(x + paso / 2)}\" y=\"{alto - 8}\" text-anchor=\"middle\" font-size=\"11\" fill=\"#64748b\">{n}</text>");
            var detalle = $"Día {n}|" + (d.Cumplimiento is null ? "Sin meta" : $"{Porcentaje(d.Cumplimiento)} · {TextoEstado(d.Estado, "Meta cumplida")}");
            s.Append($"<rect x=\"{N(x)}\" y=\"{arriba}\" width=\"{N(paso)}\" height=\"{alto - arriba - abajo}\" fill=\"transparent\" data-detalle=\"{E(detalle)}\"/>");
        }
        s.Append("</svg><div class=\"tooltip pointer-events-none absolute top-0 hidden rounded-lg border border-slate-200 bg-white px-3 py-2 text-xs shadow-md\"></div></div></figure>");
        return new HtmlString(s.ToString());
    }
}
