using System.Globalization;
using System.Text.RegularExpressions;

namespace PulsoComercialAurora.Motor;

// Un mes calendario. Las metas tienen vigencia mensual.
public readonly record struct Periodo(int Anio, int Mes)
{
    public string Texto => $"{Anio:D4}-{Mes:D2}";
    public override string ToString() => Texto;
}

// Funciones de fechas. Las fechas son DateOnly: no dependen de la zona horaria
// del servidor; "hoy" se calcula siempre en la zona configurada (Panamá).
public static partial class Fechas
{
    public static DateOnly HoyEn(string zonaHoraria, DateTimeOffset? ahora = null)
    {
        var zona = BuscarZona(zonaHoraria);
        var local = TimeZoneInfo.ConvertTime(ahora ?? DateTimeOffset.UtcNow, zona);
        return DateOnly.FromDateTime(local.DateTime);
    }

    // Windows Server reconoce los nombres IANA (America/Panama) desde .NET 6 con
    // ICU; si no, se usa el nombre de Windows equivalente.
    static TimeZoneInfo BuscarZona(string id)
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
        catch (TimeZoneNotFoundException) when (id == "America/Panama")
        {
            return TimeZoneInfo.FindSystemTimeZoneById("SA Pacific Standard Time");
        }
    }

    // Día de la semana ISO: 1 = lunes … 7 = domingo.
    public static int DiaIso(DateOnly fecha) =>
        fecha.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)fecha.DayOfWeek;

    public static DateOnly LunesDe(DateOnly fecha) => fecha.AddDays(1 - DiaIso(fecha));

    public static Periodo PeriodoDe(DateOnly fecha) => new(fecha.Year, fecha.Month);

    public static int DiasDelMes(Periodo p) => DateTime.DaysInMonth(p.Anio, p.Mes);

    public static DateOnly FechaDe(Periodo p, int dia) => new(p.Anio, p.Mes, dia);

    public static DateOnly InicioMes(Periodo p) => FechaDe(p, 1);

    public static DateOnly FinMes(Periodo p) => FechaDe(p, DiasDelMes(p));

    public static Periodo PeriodoAnterior(Periodo p) =>
        p.Mes == 1 ? new(p.Anio - 1, 12) : new(p.Anio, p.Mes - 1);

    // Lee "AAAA-MM"; si falta, es inválido o es posterior a `maximo`, devuelve `maximo`.
    public static Periodo LeerPeriodo(string? texto, Periodo maximo)
    {
        var m = FormatoPeriodo().Match(texto ?? "");
        if (!m.Success) return maximo;
        var p = new Periodo(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value));
        if (p.Mes is < 1 or > 12 || p.Anio < 2020) return maximo;
        return string.CompareOrdinal(p.Texto, maximo.Texto) > 0 ? maximo : p;
    }

    public static bool EsFecha(string? texto, out DateOnly fecha) =>
        DateOnly.TryParseExact(texto, "yyyy-MM-dd", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out fecha);

    public static string Iso(DateOnly fecha) =>
        fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    [GeneratedRegex(@"^(\d{4})-(\d{2})$")]
    private static partial Regex FormatoPeriodo();
}
