namespace PulsoComercialAurora.Motor;

// Motor Pulso: todos los cálculos y semáforos de la ficha (secciones 6, 7 y 15).
// Son funciones puras: reciben filas ya leídas y no consultan la base de datos.

public enum Actividad { Llamadas, Reuniones, Visitas, Propuestas, Seguimientos, Prospectos }

public enum Estado { Verde, Amarillo, Rojo, EnCurso, SinMeta, NoLaboral }

// Cantidades de un día por actividad.
public sealed class FilaActividad
{
    public DateOnly Fecha { get; init; }
    public int[] Valores { get; init; } = new int[Pulso.Actividades.Length];
    public int this[Actividad a] => Valores[(int)a];
}

public sealed record FilaVenta(
    Guid Id, DateOnly Fecha, string Cliente, string Producto, decimal Monto, string? Notas = null);

public sealed record FilaMetaVenta(Periodo Periodo, decimal Monto);

public sealed record FilaMetaActividad(Periodo Periodo, Actividad Actividad, int? MetaDiaria);

public sealed record LecturaActividad(
    Actividad Actividad, int Realizado, int? Meta, double? Cumplimiento, Estado Estado);

public sealed record PulsoDia(DateOnly Fecha, double? Cumplimiento, Estado Estado,
    IReadOnlyList<LecturaActividad> Detalle);

public sealed record PulsoSemana(DateOnly Lunes, DateOnly Domingo, double? Cumplimiento,
    double Esperado, Estado Estado, IReadOnlyList<LecturaActividad> Detalle);

public sealed record PulsoResultados(decimal? Meta, decimal Vendido, double? Cumplimiento,
    double Esperado, decimal? Brecha, Estado Estado);

public sealed record PuntoVentas(int Dia, decimal? Acumulado, decimal? Esperado);

public sealed record VistaPulso(
    Periodo Periodo,
    bool EsActual,
    DateOnly Corte,
    PulsoResultados Resultados,
    PulsoDia? Dia, // solo en el período en curso
    PulsoSemana Semana,
    IReadOnlyList<PulsoSemana> Semanas, // semanas cuyo lunes cae en el período
    IReadOnlyList<PulsoDia> Dias, // del día 1 al corte
    IReadOnlyList<PuntoVentas> SerieVentas,
    IReadOnlyList<FilaVenta> Ventas);

public sealed record Contexto(
    DateOnly Hoy,
    IReadOnlyList<int> DiasLaborales,
    IReadOnlyList<FilaActividad> Actividades,
    IReadOnlyList<FilaMetaActividad> MetasActividad);

public sealed record EntradaVista(
    DateOnly Hoy,
    Periodo Periodo,
    IReadOnlyList<int> DiasLaborales,
    IReadOnlyList<FilaVenta> Ventas,
    IReadOnlyList<FilaActividad> Actividades,
    IReadOnlyList<FilaMetaVenta> MetasVentas,
    IReadOnlyList<FilaMetaActividad> MetasActividad);

public static class Pulso
{
    public static readonly Actividad[] Actividades = Enum.GetValues<Actividad>();

    public const double ToleranciaRitmo = 5; // puntos porcentuales
    public const double UmbralAmarilloDiario = 95; // % al cierre del día

    public static string Nombre(Actividad a) => a switch
    {
        Actividad.Llamadas => "Llamadas",
        Actividad.Reuniones => "Reuniones",
        Actividad.Visitas => "Visitas",
        Actividad.Propuestas => "Propuestas",
        Actividad.Seguimientos => "Seguimientos",
        Actividad.Prospectos => "Nuevos prospectos",
        _ => a.ToString(),
    };

    // Clave en minúsculas, igual que en la base de datos y los formularios.
    public static string Clave(Actividad a) => a.ToString().ToLowerInvariant();

    public static bool TryActividad(string? clave, out Actividad actividad) =>
        Enum.TryParse(clave, ignoreCase: true, out actividad) && Enum.IsDefined(actividad);

    // Ritmo: compara el cumplimiento con el avance esperado a la fecha.
    public static Estado SemaforoRitmo(double cumplimiento, double esperado)
    {
        if (cumplimiento >= esperado) return Estado.Verde;
        if (cumplimiento >= esperado - ToleranciaRitmo) return Estado.Amarillo;
        return Estado.Rojo;
    }

    // Diario: no se juzga un día que todavía no termina.
    static Estado SemaforoDiario(double cumplimiento, bool laboral, bool cerrado)
    {
        if (cumplimiento >= 100) return Estado.Verde;
        if (!laboral) return Estado.NoLaboral;
        if (!cerrado) return Estado.EnCurso;
        return cumplimiento >= UmbralAmarilloDiario ? Estado.Amarillo : Estado.Rojo;
    }

    // Promedio del cumplimiento de las actividades con meta, cada una topada en 100.
    static double? PromedioTopado(IEnumerable<LecturaActividad> detalle)
    {
        var conMeta = detalle.Where(l => l.Cumplimiento is not null).ToList();
        if (conMeta.Count == 0) return null;
        return conMeta.Sum(l => Math.Min(l.Cumplimiento!.Value, 100)) / conMeta.Count;
    }

    public static PulsoResultados CalcularResultados(
        decimal vendido, decimal? meta, Periodo periodo, DateOnly corte)
    {
        var esperado = (double)corte.Day / Fechas.DiasDelMes(periodo) * 100;
        if (meta is null || meta <= 0)
            return new(null, vendido, null, esperado, null, Estado.SinMeta);
        var cumplimiento = (double)(vendido / meta.Value) * 100;
        return new(meta, vendido, cumplimiento, esperado, meta - vendido,
            SemaforoRitmo(cumplimiento, esperado));
    }

    // Solo se carga la meta diaria; la semanal y la mensual se derivan de ella.
    static int? MetaDiariaDe(Contexto ctx, Periodo periodo, Actividad actividad) =>
        ctx.MetasActividad
            .FirstOrDefault(m => m.Periodo == periodo && m.Actividad == actividad)
            ?.MetaDiaria;

    // Días laborales de un mes, para mostrar la meta mensual de actividad.
    public static int DiasLaboralesDelMes(Periodo periodo, IReadOnlyCollection<int> diasLaborales)
    {
        var total = 0;
        for (var dia = 1; dia <= Fechas.DiasDelMes(periodo); dia++)
            if (diasLaborales.Contains(Fechas.DiaIso(Fechas.FechaDe(periodo, dia)))) total++;
        return total;
    }

    public static PulsoDia CalcularDia(Contexto ctx, DateOnly fecha)
    {
        var laboral = ctx.DiasLaborales.Contains(Fechas.DiaIso(fecha));
        var cerrado = fecha < ctx.Hoy;
        var fila = ctx.Actividades.FirstOrDefault(a => a.Fecha == fecha);
        var detalle = Actividades.Select(actividad =>
        {
            var realizado = fila?[actividad] ?? 0;
            var meta = MetaDiariaDe(ctx, Fechas.PeriodoDe(fecha), actividad);
            if (meta is null)
                return new LecturaActividad(actividad, realizado, null, null, Estado.SinMeta);
            var cumplimiento = (double)realizado / meta.Value * 100;
            return new LecturaActividad(actividad, realizado, meta, cumplimiento,
                SemaforoDiario(cumplimiento, laboral, cerrado));
        }).ToList();
        var total = PromedioTopado(detalle);
        return new PulsoDia(fecha, total,
            total is null ? Estado.SinMeta : SemaforoDiario(total.Value, laboral, cerrado),
            detalle);
    }

    // Semana de lunes a domingo, leída a la fecha de corte. La meta semanal es la
    // diaria vigente el lunes (aunque la semana cruce a otro mes) por los días
    // laborales de la semana: con lunes a viernes, la diaria por 5.
    public static PulsoSemana CalcularSemana(Contexto ctx, DateOnly lunes, DateOnly corte)
    {
        var domingo = lunes.AddDays(6);
        var hasta = corte < domingo ? corte : domingo;
        var laborales = 0;
        var transcurridos = 0;
        for (var i = 0; i < 7; i++)
        {
            var dia = lunes.AddDays(i);
            if (!ctx.DiasLaborales.Contains(Fechas.DiaIso(dia))) continue;
            laborales++;
            // El día en curso no cuenta hasta que termina: no se exige ritmo por
            // un día que el vendedor todavía está trabajando.
            if (dia <= hasta && dia < ctx.Hoy) transcurridos++;
        }
        var esperado = laborales == 0 ? 100 : (double)transcurridos / laborales * 100;

        var filas = ctx.Actividades.Where(a => a.Fecha >= lunes && a.Fecha <= hasta).ToList();
        var detalle = Actividades.Select(actividad =>
        {
            var realizado = filas.Sum(f => f[actividad]);
            var diaria = MetaDiariaDe(ctx, Fechas.PeriodoDe(lunes), actividad);
            int? meta = diaria is null || laborales == 0 ? null : diaria * laborales;
            if (meta is null)
                return new LecturaActividad(actividad, realizado, null, null, Estado.SinMeta);
            var cumplimiento = (double)realizado / meta.Value * 100;
            return new LecturaActividad(actividad, realizado, meta, cumplimiento,
                SemaforoRitmo(cumplimiento, esperado));
        }).ToList();
        var total = PromedioTopado(detalle);
        return new PulsoSemana(lunes, domingo, total, esperado,
            total is null ? Estado.SinMeta : SemaforoRitmo(total.Value, esperado), detalle);
    }

    // Arma todo lo que muestran los dashboards para un vendedor y un período.
    // El corte es hoy en el mes en curso y el último día en meses anteriores.
    public static VistaPulso ConstruirVista(EntradaVista e)
    {
        var (periodo, hoy) = (e.Periodo, e.Hoy);
        var inicio = Fechas.InicioMes(periodo);
        var fin = Fechas.FinMes(periodo);
        var corte = hoy < fin ? (hoy < inicio ? inicio : hoy) : fin;
        var esActual = Fechas.PeriodoDe(hoy) == periodo;
        var ctx = new Contexto(hoy, e.DiasLaborales, e.Actividades, e.MetasActividad);

        var ventas = e.Ventas
            .Where(v => Fechas.PeriodoDe(v.Fecha) == periodo)
            .OrderByDescending(v => v.Fecha)
            .ToList();
        var vendido = ventas.Sum(v => v.Monto);
        var meta = e.MetasVentas.FirstOrDefault(m => m.Periodo == periodo)?.Monto;

        var totalDias = Fechas.DiasDelMes(periodo);
        var serie = new List<PuntoVentas>(totalDias);
        decimal acumulado = 0;
        for (var dia = 1; dia <= totalDias; dia++)
        {
            var fecha = Fechas.FechaDe(periodo, dia);
            acumulado += ventas.Where(v => v.Fecha == fecha).Sum(v => v.Monto);
            serie.Add(new PuntoVentas(dia,
                fecha <= corte ? acumulado : null,
                meta is null ? null : meta.Value * dia / totalDias));
        }

        var dias = new List<PulsoDia>();
        for (var f = inicio; f <= corte; f = f.AddDays(1)) dias.Add(CalcularDia(ctx, f));

        var semanas = new List<PulsoSemana>();
        var lunes = Fechas.LunesDe(inicio);
        if (lunes < inicio) lunes = lunes.AddDays(7);
        for (; lunes <= corte; lunes = lunes.AddDays(7)) semanas.Add(CalcularSemana(ctx, lunes, hoy));

        return new VistaPulso(
            periodo,
            esActual,
            corte,
            CalcularResultados(vendido, meta, periodo, corte),
            esActual ? CalcularDia(ctx, corte) : null,
            CalcularSemana(ctx, Fechas.LunesDe(corte), corte),
            semanas,
            dias,
            serie,
            ventas);
    }
}
