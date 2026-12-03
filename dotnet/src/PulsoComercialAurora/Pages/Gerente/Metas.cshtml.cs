using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PulsoComercialAurora.Datos;
using PulsoComercialAurora.Motor;
using PulsoComercialAurora.Servicios;

namespace PulsoComercialAurora.Pages.Gerente;

// Metas generales del período (aplican a todos) y ajuste individual: un
// incremento sobre la general para una persona en particular. Solo se carga la
// meta diaria de actividad; la semanal y la mensual se calculan.
public class MetasModel : PaginaGerente
{
    static readonly Periodo SinLimite = new(2100, 12);

    public Periodo Periodo { get; private set; }
    public Configuracion Config { get; private set; } = new();
    public List<Usuario> Vendedores { get; private set; } = [];
    public Usuario? Vendedor { get; private set; }
    public MetasLeidas Metas { get; private set; } = null!;
    public bool Sugeridas { get; private set; }
    public decimal? GeneralVentas { get; private set; }
    public Dictionary<Actividad, int?> GeneralDiaria { get; } = [];
    public decimal? IncrementoVentas { get; private set; }
    public Dictionary<Actividad, int?> IncrementoDiario { get; } = [];
    public int DiasSemana { get; private set; }
    public int DiasMes { get; private set; }

    static bool Es(int anio, int mes, Periodo p) => anio == p.Anio && mes == p.Mes;

    public async Task OnGetAsync(string? periodo, Guid? vendedor)
    {
        Config = await Pulso.ConfiguracionAsync();
        var actual = await Pulso.PeriodoActualAsync();
        Periodo = string.IsNullOrEmpty(periodo) ? actual : Fechas.LeerPeriodo(periodo, SinLimite);
        var previo = Fechas.PeriodoAnterior(Periodo);
        Vendedores = await Pulso.ListarVendedoresAsync();
        Vendedor = Vendedores.FirstOrDefault(v => v.Id == vendedor) ?? Vendedores.FirstOrDefault();
        Metas = await Pulso.LeerMetasAsync([Periodo, previo], Vendedores.Select(v => v.Id).ToList());

        // Si el período no tiene metas generales se proponen las del mes anterior.
        var vacio = !Metas.GeneralesVentas.Any(m => Es(m.Anio, m.Mes, Periodo))
                    && !Metas.GeneralesActividad.Any(m => Es(m.Anio, m.Mes, Periodo));
        var hayPrevias = Metas.GeneralesVentas.Any(m => Es(m.Anio, m.Mes, previo))
                         || Metas.GeneralesActividad.Any(m => Es(m.Anio, m.Mes, previo));
        Sugeridas = vacio && hayPrevias;
        var fuente = Sugeridas ? previo : Periodo;

        GeneralVentas = Metas.GeneralesVentas.FirstOrDefault(m => Es(m.Anio, m.Mes, fuente))?.Monto;
        IncrementoVentas = Metas.AjustesVentas
            .FirstOrDefault(m => m.VendedorId == Vendedor?.Id && Es(m.Anio, m.Mes, fuente))?.Incremento;
        foreach (var a in Motor.Pulso.Actividades)
        {
            var clave = Motor.Pulso.Clave(a);
            GeneralDiaria[a] = Metas.GeneralesActividad
                .FirstOrDefault(m => Es(m.Anio, m.Mes, fuente) && m.Actividad == clave)?.MetaDiaria;
            IncrementoDiario[a] = Metas.AjustesActividad
                .FirstOrDefault(m => m.VendedorId == Vendedor?.Id && Es(m.Anio, m.Mes, fuente) && m.Actividad == clave)
                ?.IncrementoDiario;
        }

        DiasSemana = Config.ListaDiasLaborales.Length;
        DiasMes = Motor.Pulso.DiasLaboralesDelMes(Periodo, Config.ListaDiasLaborales);
    }

    public (decimal? Meta, bool ConAjuste) MetaDe(Usuario v)
    {
        var (ventas, _) = ServicioPulso.MetasEfectivas(Metas, v.Id, [Periodo]);
        var conAjuste = Metas.AjustesVentas.Any(a => a.VendedorId == v.Id && Es(a.Anio, a.Mes, Periodo))
                        || Metas.AjustesActividad.Any(a => a.VendedorId == v.Id && Es(a.Anio, a.Mes, Periodo));
        return (ventas.FirstOrDefault()?.Monto, conAjuste);
    }

    Periodo? LeerPeriodoFormulario() =>
        int.TryParse(Campo("anio"), out var anio) && int.TryParse(Campo("mes"), out var mes) && mes is >= 1 and <= 12 && anio is >= 2020 and <= 2100
            ? new Periodo(anio, mes) : null;

    string Volver(Periodo p, Guid? vendedor = null) =>
        $"/gerente/metas?periodo={p.Texto}" + (vendedor is null ? "" : $"&vendedor={vendedor}#ajuste");

    public async Task<IActionResult> OnPostGeneralesAsync()
    {
        if (LeerPeriodoFormulario() is not { } p) return Error("Elige un período válido.");
        var volver = Volver(p);
        var (montoValido, monto) = MontoOpcional("monto");
        if (!montoValido) return Error("La meta de ventas debe ser mayor que cero.", volver);

        var diarias = new Dictionary<string, int?>();
        foreach (var a in Motor.Pulso.Actividades)
        {
            var clave = Motor.Pulso.Clave(a);
            var (valido, valor) = EnteroPositivoOpcional($"diaria_{clave}");
            if (!valido) return Error("Las metas diarias deben ser enteros mayores que cero, o quedar vacías.", volver);
            diarias[clave] = valor;
        }

        var ventas = await Db.MetasGeneralesVentas.FindAsync(p.Anio, p.Mes);
        if (monto is null) { if (ventas is not null) Db.MetasGeneralesVentas.Remove(ventas); }
        else if (ventas is null) Db.MetasGeneralesVentas.Add(new MetaGeneralVentas { Anio = p.Anio, Mes = p.Mes, Monto = monto.Value });
        else ventas.Monto = monto.Value;

        var existentes = await Db.MetasGeneralesActividad.Where(m => m.Anio == p.Anio && m.Mes == p.Mes).ToListAsync();
        foreach (var (clave, valor) in diarias)
        {
            var fila = existentes.FirstOrDefault(m => m.Actividad == clave);
            if (valor is null) { if (fila is not null) Db.MetasGeneralesActividad.Remove(fila); }
            else if (fila is null) Db.MetasGeneralesActividad.Add(new MetaGeneralActividad { Anio = p.Anio, Mes = p.Mes, Actividad = clave, MetaDiaria = valor.Value });
            else fila.MetaDiaria = valor.Value;
        }
        await Db.SaveChangesAsync();
        return Ok("Metas generales guardadas. Ya aplican a todo el equipo.", volver);
    }

    public async Task<IActionResult> OnPostAjusteAsync(Guid vendedorId)
    {
        if (LeerPeriodoFormulario() is not { } p) return Error("Elige un período válido.");
        var volver = Volver(p, vendedorId);
        if (!await Db.Users.AnyAsync(u => u.Id == vendedorId && u.Rol == Roles.Vendedor))
            return Error("Elige un Desarrollador de Negocios.", volver);
        var (incrementoValido, incremento) = MontoOpcional("incremento_ventas");
        if (!incrementoValido) return Error("El incremento de ventas debe ser mayor que cero, o quedar vacío.", volver);

        var incrementos = new Dictionary<string, int?>();
        foreach (var a in Motor.Pulso.Actividades)
        {
            var clave = Motor.Pulso.Clave(a);
            var (valido, valor) = EnteroPositivoOpcional($"incremento_{clave}");
            if (!valido) return Error("Los incrementos deben ser enteros mayores que cero, o quedar vacíos.", volver);
            incrementos[clave] = valor;
        }

        var ventas = await Db.AjustesMetaVentas.FindAsync(vendedorId, p.Anio, p.Mes);
        if (incremento is null) { if (ventas is not null) Db.AjustesMetaVentas.Remove(ventas); }
        else if (ventas is null) Db.AjustesMetaVentas.Add(new AjusteMetaVentas { VendedorId = vendedorId, Anio = p.Anio, Mes = p.Mes, Incremento = incremento.Value });
        else ventas.Incremento = incremento.Value;

        var existentes = await Db.AjustesMetaActividad
            .Where(m => m.VendedorId == vendedorId && m.Anio == p.Anio && m.Mes == p.Mes).ToListAsync();
        foreach (var (clave, valor) in incrementos)
        {
            var fila = existentes.FirstOrDefault(m => m.Actividad == clave);
            if (valor is null) { if (fila is not null) Db.AjustesMetaActividad.Remove(fila); }
            else if (fila is null) Db.AjustesMetaActividad.Add(new AjusteMetaActividad { VendedorId = vendedorId, Anio = p.Anio, Mes = p.Mes, Actividad = clave, IncrementoDiario = valor.Value });
            else fila.IncrementoDiario = valor.Value;
        }
        await Db.SaveChangesAsync();
        return Ok("Ajuste guardado.", volver);
    }
}
