using Microsoft.EntityFrameworkCore;
using PulsoComercialAurora.Datos;
using PulsoComercialAurora.Motor;

namespace PulsoComercialAurora.Servicios;

public sealed record MetasLeidas(
    List<MetaGeneralVentas> GeneralesVentas,
    List<MetaGeneralActividad> GeneralesActividad,
    List<AjusteMetaVentas> AjustesVentas,
    List<AjusteMetaActividad> AjustesActividad);

public sealed record FilaEquipo(Usuario Vendedor, VistaPulso Vista);

public sealed record Nota(DateOnly Fecha, string Campo, string Texto);

// Una reunión o propuesta con su cliente y los servicios ofrecidos.
public sealed record LineaCliente(DateOnly Fecha, string Actividad, string Cliente, IReadOnlyList<string> Servicios);

// Lecturas de la base de datos para los dashboards. Quien llama decide de qué
// vendedores pide datos: un vendedor solo pide los suyos.
public class ServicioPulso(PulsoDbContext db)
{
    Configuracion? config;

    public async Task<Configuracion> ConfiguracionAsync() =>
        config ??= await db.Configuracion.AsNoTracking().FirstOrDefaultAsync() ?? new Configuracion();

    public async Task<DateOnly> HoyAsync() => Fechas.HoyEn((await ConfiguracionAsync()).ZonaHoraria);

    public async Task<Periodo> PeriodoActualAsync() => Fechas.PeriodoDe(await HoyAsync());

    public Task<List<Usuario>> ListarVendedoresAsync() =>
        db.Users.AsNoTracking()
            .Where(u => u.Rol == Roles.Vendedor && u.Activo)
            .OrderBy(u => u.Nombre)
            .ToListAsync();

    static bool En(int anio, int mes, IEnumerable<Periodo> periodos) =>
        periodos.Any(p => p.Anio == anio && p.Mes == mes);

    // Metas generales y ajustes de los períodos pedidos.
    public async Task<MetasLeidas> LeerMetasAsync(IReadOnlyList<Periodo> periodos, IReadOnlyList<Guid> vendedorIds)
    {
        var anios = periodos.Select(p => p.Anio).Distinct().ToList();
        var gv = await db.MetasGeneralesVentas.AsNoTracking().Where(m => anios.Contains(m.Anio)).ToListAsync();
        var ga = await db.MetasGeneralesActividad.AsNoTracking().Where(m => anios.Contains(m.Anio)).ToListAsync();
        var av = await db.AjustesMetaVentas.AsNoTracking()
            .Where(m => anios.Contains(m.Anio) && vendedorIds.Contains(m.VendedorId)).ToListAsync();
        var aa = await db.AjustesMetaActividad.AsNoTracking()
            .Where(m => anios.Contains(m.Anio) && vendedorIds.Contains(m.VendedorId)).ToListAsync();
        return new(
            gv.Where(m => En(m.Anio, m.Mes, periodos)).ToList(),
            ga.Where(m => En(m.Anio, m.Mes, periodos)).ToList(),
            av.Where(m => En(m.Anio, m.Mes, periodos)).ToList(),
            aa.Where(m => En(m.Anio, m.Mes, periodos)).ToList());
    }

    // Meta de cada vendedor = general + su ajuste. Sin general ni ajuste: sin meta.
    public static (List<FilaMetaVenta> Ventas, List<FilaMetaActividad> Actividad) MetasEfectivas(
        MetasLeidas metas, Guid vendedorId, IEnumerable<Periodo> periodos)
    {
        var ventas = new List<FilaMetaVenta>();
        var actividad = new List<FilaMetaActividad>();
        foreach (var p in periodos)
        {
            var general = metas.GeneralesVentas.FirstOrDefault(m => m.Anio == p.Anio && m.Mes == p.Mes)?.Monto ?? 0;
            var ajuste = metas.AjustesVentas
                .FirstOrDefault(m => m.VendedorId == vendedorId && m.Anio == p.Anio && m.Mes == p.Mes)?.Incremento ?? 0;
            if (general + ajuste > 0) ventas.Add(new(p, general + ajuste));

            foreach (var a in Pulso.Actividades)
            {
                var clave = Pulso.Clave(a);
                var diaria = metas.GeneralesActividad
                    .FirstOrDefault(m => m.Anio == p.Anio && m.Mes == p.Mes && m.Actividad == clave)?.MetaDiaria ?? 0;
                var extra = metas.AjustesActividad
                    .FirstOrDefault(m => m.VendedorId == vendedorId && m.Anio == p.Anio && m.Mes == p.Mes && m.Actividad == clave)
                    ?.IncrementoDiario ?? 0;
                if (diaria + extra > 0) actividad.Add(new(p, a, diaria + extra));
            }
        }
        return (ventas, actividad);
    }

    // Lee las filas del período para los vendedores pedidos y arma una vista por
    // vendedor. Incluye la semana que empieza en el mes anterior.
    public async Task<Dictionary<Guid, VistaPulso>> CargarVistasAsync(Periodo periodo, IReadOnlyList<Guid> ids)
    {
        var vistas = new Dictionary<Guid, VistaPulso>();
        if (ids.Count == 0) return vistas;

        var cfg = await ConfiguracionAsync();
        var hoy = Fechas.HoyEn(cfg.ZonaHoraria);
        var desde = Fechas.InicioMes(periodo);
        var finMes = Fechas.FinMes(periodo);
        // La última semana del período puede terminar en el mes siguiente.
        var hasta = Fechas.LunesDe(finMes).AddDays(6);
        var lunesInicial = Fechas.LunesDe(desde);
        Periodo[] periodos = [periodo, Fechas.PeriodoAnterior(periodo)];

        var ventas = await db.Ventas.AsNoTracking()
            .Where(v => ids.Contains(v.VendedorId) && v.Fecha >= desde && v.Fecha <= finMes)
            .Select(v => new { v.VendedorId, Fila = new FilaVenta(v.Id, v.Fecha, v.Cliente, v.Producto!.Nombre, v.Monto, v.Notas) })
            .ToListAsync();
        var actividades = await db.Actividades.AsNoTracking()
            .Where(a => ids.Contains(a.VendedorId) && a.Fecha >= lunesInicial && a.Fecha <= hasta)
            .ToListAsync();
        var metas = await LeerMetasAsync(periodos, ids);

        foreach (var id in ids)
        {
            var (metasVentas, metasActividad) = MetasEfectivas(metas, id, periodos);
            vistas[id] = Pulso.ConstruirVista(new EntradaVista(
                hoy,
                periodo,
                cfg.ListaDiasLaborales,
                ventas.Where(v => v.VendedorId == id).Select(v => v.Fila).ToList(),
                actividades.Where(a => a.VendedorId == id).Select(a => a.AFila()).ToList(),
                metasVentas,
                metasActividad));
        }
        return vistas;
    }

    public async Task<VistaPulso> CargarVistaAsync(Guid vendedorId, Periodo periodo) =>
        (await CargarVistasAsync(periodo, [vendedorId]))[vendedorId];

    public async Task<List<FilaEquipo>> CargarEquipoAsync(Periodo periodo)
    {
        var vendedores = await ListarVendedoresAsync();
        var vistas = await CargarVistasAsync(periodo, vendedores.Select(v => v.Id).ToList());
        return vendedores.Select(v => new FilaEquipo(v, vistas[v.Id])).ToList();
    }

    // Notas que dejó el vendedor en el período, de la más reciente a la más antigua.
    public async Task<List<LineaCliente>> CargarClientesAsync(Guid vendedorId, Periodo periodo)
    {
        var desde = Fechas.InicioMes(periodo);
        var hasta = Fechas.FinMes(periodo);
        var filas = await (
            from r in db.Actividades.AsNoTracking()
            where r.VendedorId == vendedorId && r.Fecha >= desde && r.Fecha <= hasta
            from d in r.Detalles
            select new
            {
                r.Fecha,
                d.Actividad,
                d.Orden,
                d.Cliente,
                Servicios = d.Servicios.Select(s => s.Producto!.Nombre).ToList(),
            }).ToListAsync();
        return filas
            .OrderByDescending(f => f.Fecha).ThenBy(f => f.Actividad).ThenBy(f => f.Orden)
            .Select(f => new LineaCliente(
                f.Fecha,
                f.Actividad == "reuniones" ? "Reunión" : "Propuesta",
                f.Cliente,
                f.Servicios.Order().ToList()))
            .ToList();
    }

    public async Task<List<Nota>> CargarNotasAsync(Guid vendedorId, Periodo periodo)
    {
        var desde = Fechas.InicioMes(periodo);
        var hasta = Fechas.FinMes(periodo);
        var notas = new List<Nota>();
        var registros = await db.Actividades.AsNoTracking()
            .Where(a => a.VendedorId == vendedorId && a.Fecha >= desde && a.Fecha <= hasta)
            .ToListAsync();
        foreach (var r in registros)
        {
            var delDia = r.Notas;
            foreach (var a in Pulso.Actividades)
                if (delDia.TryGetValue(Pulso.Clave(a), out var texto) && !string.IsNullOrWhiteSpace(texto))
                    notas.Add(new(r.Fecha, Pulso.Nombre(a), texto.Trim()));
        }
        var ventas = await db.Ventas.AsNoTracking()
            .Where(v => v.VendedorId == vendedorId && v.Fecha >= desde && v.Fecha <= hasta && v.Notas != null)
            .ToListAsync();
        foreach (var v in ventas.Where(v => !string.IsNullOrWhiteSpace(v.Notas)))
            notas.Add(new(v.Fecha, $"Venta · {v.Cliente}", v.Notas!.Trim()));
        return notas.OrderByDescending(n => n.Fecha).ToList();
    }
}
