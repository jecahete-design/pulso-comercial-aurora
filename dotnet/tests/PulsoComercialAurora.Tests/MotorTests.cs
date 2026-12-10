using PulsoComercialAurora.Motor;
using static PulsoComercialAurora.Motor.Pulso;

namespace PulsoComercialAurora.Tests;

// Mismos casos que las pruebas del motor en TypeScript: ejemplos de la ficha,
// días en curso, topes, sin meta, días no laborales y semanas entre meses.
public class MotorTests
{
    static readonly Periodo Oct = new(2026, 10); // 31 días; el 1 es jueves, el 5 es lunes
    static readonly Periodo Sep = new(2026, 9);
    static readonly int[] LV = [1, 2, 3, 4, 5];

    static DateOnly F(string iso) => DateOnly.Parse(iso);

    static FilaActividad Act(string fecha, int llamadas = 0, int reuniones = 0, int visitas = 0,
        int propuestas = 0, int seguimientos = 0, int prospectos = 0) =>
        new() { Fecha = F(fecha), Valores = [llamadas, reuniones, visitas, propuestas, seguimientos, prospectos] };

    static FilaActividad Todas(string fecha, int n) => Act(fecha, n, n, n, n, n, n);

    static List<FilaMetaActividad> Metas(Periodo p, int? diaria, params Actividad[] solo) =>
        (solo.Length == 0 ? Actividades : solo).Select(a => new FilaMetaActividad(p, a, diaria)).ToList();

    static Contexto Ctx(string hoy, List<FilaMetaActividad> metas, params FilaActividad[] filas) =>
        new(F(hoy), LV, filas, metas);

    static LecturaActividad De(IEnumerable<LecturaActividad> detalle, Actividad a) =>
        detalle.First(l => l.Actividad == a);

    // --- fechas ---------------------------------------------------------------

    [Fact]
    public void CalculaDiaDeLaSemanaYLunes()
    {
        Assert.Equal(1, Fechas.DiaIso(F("2026-10-05")));
        Assert.Equal(7, Fechas.DiaIso(F("2026-10-04")));
        Assert.Equal(F("2026-09-28"), Fechas.LunesDe(F("2026-10-01")));
        Assert.Equal(F("2026-10-05"), Fechas.LunesDe(F("2026-10-11")));
    }

    [Fact]
    public void UsaLaFechaDePanamaNoLaUtc()
    {
        // 03:00 UTC del día 6 todavía es día 5 en Panamá (UTC-5)
        Assert.Equal(F("2026-10-05"),
            Fechas.HoyEn("America/Panama", DateTimeOffset.Parse("2026-10-06T03:00:00Z")));
    }

    [Fact]
    public void NoAceptaPeriodosFuturosNiInvalidos()
    {
        Assert.Equal(Sep, Fechas.LeerPeriodo("2026-09", Oct));
        Assert.Equal(Oct, Fechas.LeerPeriodo("2026-11", Oct));
        Assert.Equal(Oct, Fechas.LeerPeriodo("abc", Oct));
        Assert.Equal(Oct, Fechas.LeerPeriodo(null, Oct));
    }

    // --- semáforo de ritmo ----------------------------------------------------

    [Theory]
    [InlineData(40, 40, Estado.Verde)]
    [InlineData(41, 40, Estado.Verde)]
    [InlineData(39.9, 40, Estado.Amarillo)]
    [InlineData(35, 40, Estado.Amarillo)]
    [InlineData(34.9, 40, Estado.Rojo)]
    public void SemaforoDeRitmoConToleranciaDeCincoPuntos(double cumplimiento, double esperado, Estado estado) =>
        Assert.Equal(estado, SemaforoRitmo(cumplimiento, esperado));

    // --- resultados mensuales -------------------------------------------------

    [Fact]
    public void TreintaPorCientoElDiaDosEsVerdeYElVeinteRojo()
    {
        Assert.Equal(Estado.Verde, CalcularResultados(7500, 25000, Oct, F("2026-10-02")).Estado);
        Assert.Equal(Estado.Rojo, CalcularResultados(7500, 25000, Oct, F("2026-10-20")).Estado);
    }

    [Fact]
    public void CalculaCumplimientoEsperadoYBrecha()
    {
        var r = CalcularResultados(10000, 25000, Oct, F("2026-10-15"));
        Assert.Equal(40, r.Cumplimiento!.Value, 6);
        Assert.Equal(15.0 / 31 * 100, r.Esperado, 6);
        Assert.Equal(15000, r.Brecha);
        Assert.Equal(Estado.Rojo, r.Estado);
    }

    [Fact]
    public void AmarilloDentroDeLaTolerancia() =>
        Assert.Equal(Estado.Amarillo, CalcularResultados(11000, 25000, Oct, F("2026-10-15")).Estado);

    [Fact]
    public void SinMetaNoDivideEntreCero()
    {
        var r = CalcularResultados(5000, null, Oct, F("2026-10-15"));
        Assert.Equal(Estado.SinMeta, r.Estado);
        Assert.Null(r.Cumplimiento);
        Assert.Null(r.Brecha);
    }

    [Fact]
    public void BrechaNegativaCuandoSeSuperaLaMeta() =>
        Assert.Equal(-5000, CalcularResultados(30000, 25000, Oct, F("2026-10-31")).Brecha);

    // --- actividad diaria -----------------------------------------------------

    [Fact]
    public void UnDiaSinTerminarQuedaEnCurso()
    {
        var d = CalcularDia(Ctx("2026-10-05", Metas(Oct, 20), Act("2026-10-05", llamadas: 12)), F("2026-10-05"));
        var llamadas = De(d.Detalle, Actividad.Llamadas);
        Assert.Equal(60, llamadas.Cumplimiento!.Value, 6);
        Assert.Equal(Estado.EnCurso, llamadas.Estado);
        Assert.Equal(Estado.EnCurso, d.Estado);
    }

    [Fact]
    public void AlAlcanzarLaMetaEsVerdeAunqueElDiaSigaAbierto()
    {
        var d = CalcularDia(Ctx("2026-10-05", Metas(Oct, 20), Act("2026-10-05", llamadas: 21)), F("2026-10-05"));
        var llamadas = De(d.Detalle, Actividad.Llamadas);
        Assert.Equal(105, llamadas.Cumplimiento!.Value, 6);
        Assert.Equal(Estado.Verde, llamadas.Estado);
    }

    [Fact]
    public void AlCierreAmarilloEntre95y99YRojoDebajo()
    {
        var d = CalcularDia(Ctx("2026-10-07", Metas(Oct, 20), Act("2026-10-06", llamadas: 19, reuniones: 18)), F("2026-10-06"));
        Assert.Equal(Estado.Amarillo, De(d.Detalle, Actividad.Llamadas).Estado);
        Assert.Equal(Estado.Rojo, De(d.Detalle, Actividad.Reuniones).Estado);
    }

    [Fact]
    public void UnDiaLaboralCerradoSinRegistroEsRojo()
    {
        var d = CalcularDia(Ctx("2026-10-07", Metas(Oct, 20)), F("2026-10-06"));
        Assert.Equal(0, d.Cumplimiento);
        Assert.Equal(Estado.Rojo, d.Estado);
    }

    [Fact]
    public void ElPromedioTopaCadaActividadEn100()
    {
        // solo dos actividades con meta: 300% y 50% promedian 75, no 175
        var d = CalcularDia(
            Ctx("2026-10-07", Metas(Oct, 10, Actividad.Llamadas, Actividad.Visitas),
                Act("2026-10-06", llamadas: 30, visitas: 5)),
            F("2026-10-06"));
        Assert.Equal(75, d.Cumplimiento!.Value, 6);
        Assert.Equal(Estado.Rojo, d.Estado);
    }

    [Fact]
    public void SinMetasElEstadoEsSinMeta()
    {
        var d = CalcularDia(Ctx("2026-10-07", []), F("2026-10-06"));
        Assert.Equal(Estado.SinMeta, d.Estado);
        Assert.Null(d.Cumplimiento);
    }

    [Fact]
    public void SabadoYDomingoNoSeMarcanEnRojo() =>
        Assert.Equal(Estado.NoLaboral, CalcularDia(Ctx("2026-10-07", Metas(Oct, 20)), F("2026-10-04")).Estado);

    // --- actividad semanal ----------------------------------------------------

    [Fact]
    public void CuarentaPorCientoElLunesEsVerde()
    {
        var s = CalcularSemana(Ctx("2026-10-09", Metas(Oct, 20), Todas("2026-10-05", 40)), F("2026-10-05"), F("2026-10-05"));
        Assert.Equal(20, s.Esperado, 6);
        Assert.Equal(40, s.Cumplimiento!.Value, 6);
        Assert.Equal(Estado.Verde, s.Estado);
    }

    [Fact]
    public void ElDiaEnCursoNoCuentaEnElRitmoEsperado()
    {
        // miércoles por la mañana: solo lunes y martes están cerrados
        var s = CalcularSemana(Ctx("2026-10-07", Metas(Oct, 20), Todas("2026-10-05", 40)), F("2026-10-05"), F("2026-10-07"));
        Assert.Equal(40, s.Esperado, 6);
        Assert.Equal(Estado.Verde, s.Estado);
        // lunes por la mañana, sin actividad todavía: no hay brecha
        var lunes = CalcularSemana(Ctx("2026-10-05", Metas(Oct, 20)), F("2026-10-05"), F("2026-10-05"));
        Assert.Equal(0, lunes.Esperado);
        Assert.Equal(Estado.Verde, lunes.Estado);
    }

    [Fact]
    public void CuarentaPorCientoElViernesEsRojo()
    {
        var s = CalcularSemana(Ctx("2026-10-09", Metas(Oct, 20), Todas("2026-10-05", 40)), F("2026-10-05"), F("2026-10-09"));
        Assert.Equal(80, s.Esperado, 6); // viernes aún en curso
        Assert.Equal(Estado.Rojo, s.Estado);
    }

    [Fact]
    public void AmarilloDentroDeCincoPuntosDelRitmo()
    {
        // miércoles: esperado 60; acumulado 56
        var s = CalcularSemana(
            Ctx("2026-10-09", Metas(Oct, 20), Todas("2026-10-05", 30), Todas("2026-10-06", 26)),
            F("2026-10-05"), F("2026-10-07"));
        Assert.Equal(60, s.Esperado, 6);
        Assert.Equal(56, s.Cumplimiento!.Value, 6);
        Assert.Equal(Estado.Amarillo, s.Estado);
    }

    [Fact]
    public void ElFinDeSemanaElAvanceEsperadoEs100() =>
        Assert.Equal(100, CalcularSemana(Ctx("2026-10-10", Metas(Oct, 20)), F("2026-10-05"), F("2026-10-10")).Esperado);

    [Fact]
    public void RespetaDiasLaboralesConfigurados()
    {
        var ctx = new Contexto(F("2026-10-09"), [1, 2, 3, 4, 5, 6], [], Metas(Oct, 20));
        Assert.Equal(50, CalcularSemana(ctx, F("2026-10-05"), F("2026-10-07")).Esperado, 6);
    }

    [Fact]
    public void UnaSemanaQueCruzaDeMesUsaLaMetaVigenteElLunes()
    {
        var s = CalcularSemana(
            Ctx("2026-10-02", [.. Metas(Sep, 10), .. Metas(Oct, 20)],
                Todas("2026-09-28", 25), Todas("2026-10-01", 25)),
            F("2026-09-28"), F("2026-10-02"));
        Assert.Equal(50, s.Detalle[0].Meta);
        Assert.Equal(50, s.Detalle[0].Realizado);
        Assert.Equal(Estado.Verde, s.Estado);
    }

    // --- vista completa -------------------------------------------------------

    static EntradaVista Entrada(Periodo? periodo = null, bool conActividad = true) => new(
        F("2026-10-05"),
        periodo ?? Oct,
        LV,
        [
            new(Guid.NewGuid(), F("2026-10-02"), "A", "P", 3000),
            new(Guid.NewGuid(), F("2026-10-05"), "B", "P", 2000),
            new(Guid.NewGuid(), F("2026-09-20"), "C", "P", 9000),
        ],
        conActividad ? [Act("2026-10-05", llamadas: 10)] : [],
        [new(Oct, 25000), new(Sep, 10000)],
        Metas(Oct, 20));

    [Fact]
    public void SoloCuentaLasVentasDelPeriodo()
    {
        var v = ConstruirVista(Entrada());
        Assert.Equal(5000, v.Resultados.Vendido);
        Assert.Equal(2, v.Ventas.Count);
        Assert.True(v.EsActual);
        Assert.Equal(F("2026-10-05"), v.Dia?.Fecha);
    }

    [Fact]
    public void LaSerieAcumulaHastaElCorteYDejaElRestoVacio()
    {
        var v = ConstruirVista(Entrada());
        Assert.Equal(31, v.SerieVentas.Count);
        Assert.Equal(3000, v.SerieVentas[1].Acumulado);
        Assert.Equal(5000, v.SerieVentas[4].Acumulado);
        Assert.Null(v.SerieVentas[5].Acumulado);
        Assert.Equal(25000, v.SerieVentas[30].Esperado);
    }

    [Fact]
    public void LasActividadesNoAlteranElCumplimientoDeVentas() =>
        Assert.Equal(ConstruirVista(Entrada(conActividad: false)).Resultados, ConstruirVista(Entrada()).Resultados);

    [Fact]
    public void UnMesAnteriorSeLeeCompletoConSuPropiaMeta()
    {
        var v = ConstruirVista(Entrada(Sep));
        Assert.False(v.EsActual);
        Assert.Null(v.Dia);
        Assert.Equal(F("2026-09-30"), v.Corte);
        Assert.Equal(100, v.Resultados.Esperado);
        Assert.Equal(10000, v.Resultados.Meta);
        Assert.Equal(90, v.Resultados.Cumplimiento!.Value, 6);
        Assert.Equal(Estado.Rojo, v.Resultados.Estado);
        Assert.Equal(
            [F("2026-09-07"), F("2026-09-14"), F("2026-09-21"), F("2026-09-28")],
            v.Semanas.Select(s => s.Lunes));
    }

    // --- metas derivadas de la diaria -------------------------------------------

    [Fact]
    public void LaSemanalEsLaDiariaPorCincoDiasLaborales() =>
        Assert.Equal(100, CalcularSemana(Ctx("2026-10-12", Metas(Oct, 20)), F("2026-10-05"), F("2026-10-11")).Detalle[0].Meta);

    [Fact]
    public void LaMensualUsaLosDiasLaboralesDelMes()
    {
        Assert.Equal(22, DiasLaboralesDelMes(Oct, LV));
        Assert.Equal(20, DiasLaboralesDelMes(new Periodo(2026, 2), LV));
    }
}
