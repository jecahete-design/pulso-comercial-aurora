using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PulsoComercialAurora.Datos;
using PulsoComercialAurora.Motor;

namespace PulsoComercialAurora.Pages.Vendedor;

// Un registro por vendedor y día con el total de cada actividad. Si ya existe
// para esa fecha, se reemplaza. No se aceptan días futuros.
// Cada reunión y cada propuesta lleva una línea con el cliente y los servicios.
public class ActividadModel : PaginaVendedor
{
    // Tope de líneas de detalle por actividad y día.
    public const int MaximoDetalles = 50;

    public DateOnly Hoy { get; private set; }
    public DateOnly Fecha { get; private set; }
    public RegistroActividad? Registro { get; private set; }
    public List<Producto> Servicios { get; private set; } = [];

    public async Task OnGetAsync(string? fecha)
    {
        Hoy = await Pulso.HoyAsync();
        Fecha = Fechas.EsFecha(fecha, out var f) && f <= Hoy ? f : Hoy;
        Registro = await Db.Actividades.AsNoTracking()
            .Include(a => a.Detalles).ThenInclude(d => d.Servicios)
            .AsSplitQuery()
            .FirstOrDefaultAsync(a => a.VendedorId == Usuario.Id && a.Fecha == Fecha);
        var usados = Registro?.Detalles.SelectMany(d => d.Servicios).Select(s => s.ProductoId).ToHashSet() ?? [];
        Servicios = await Db.Productos.AsNoTracking()
            .Where(p => p.Activo || usados.Contains(p.Id))
            .OrderBy(p => p.Nombre)
            .ToListAsync();
    }

    // Líneas del formulario para una actividad: las guardadas y, si la cantidad
    // es mayor (registros anteriores a este cambio), líneas vacías.
    public List<DetalleActividad> Lineas(Actividad a)
    {
        var clave = Motor.Pulso.Clave(a);
        var guardadas = Registro?.Detalles.Where(d => d.Actividad == clave).OrderBy(d => d.Orden).ToList() ?? [];
        var cantidad = Math.Min(Registro?.Valor(a) ?? 0, MaximoDetalles);
        while (guardadas.Count < cantidad) guardadas.Add(new DetalleActividad { Actividad = clave, Orden = guardadas.Count });
        return guardadas.Take(cantidad).ToList();
    }

    public async Task<IActionResult> OnPostAsync(string? fecha)
    {
        var hoy = await Pulso.HoyAsync();
        if (!Fechas.EsFecha(fecha, out var dia)) return Error("Elige una fecha válida.");
        var volver = new { fecha = Fechas.Iso(dia) };
        if (dia > hoy) return Error("No puedes registrar actividad de días futuros.", volver);

        var valores = new Dictionary<Actividad, int>();
        var notas = new Dictionary<string, string>();
        foreach (var a in Motor.Pulso.Actividades)
        {
            var clave = Motor.Pulso.Clave(a);
            var texto = Campo(clave);
            var n = 0;
            if (texto != "" && (!int.TryParse(texto, NumberStyles.Integer, CultureInfo.InvariantCulture, out n) || n < 0))
                return Error("Las cantidades deben ser números enteros, sin negativos.", volver);
            valores[a] = n;
            var nota = Campo($"nota_{clave}");
            if (nota.Length > 500) return Error("Cada nota admite hasta 500 caracteres.", volver);
            if (nota != "") notas[clave] = nota;
        }

        var registro = await Db.Actividades
            .Include(a => a.Detalles).ThenInclude(d => d.Servicios)
            .AsSplitQuery()
            .FirstOrDefaultAsync(a => a.VendedorId == Usuario.Id && a.Fecha == dia);

        // Servicios válidos: los activos y los que ya tenía este día.
        var previos = registro?.Detalles.SelectMany(d => d.Servicios).Select(s => s.ProductoId).ToHashSet() ?? [];
        var permitidos = (await Db.Productos.AsNoTracking()
            .Where(p => p.Activo || previos.Contains(p.Id))
            .Select(p => p.Id)
            .ToListAsync()).ToHashSet();

        // Una línea por reunión y por propuesta: cliente y al menos un servicio.
        var lineas = new List<(string Actividad, int Orden, string Cliente, HashSet<Guid> Servicios)>();
        foreach (var a in DetalleActividad.ConDetalle)
        {
            var clave = Motor.Pulso.Clave(a);
            var nombre = Motor.Pulso.Nombre(a).ToLowerInvariant();
            if (valores[a] > MaximoDetalles)
                return Error($"Puedes registrar hasta {MaximoDetalles} {nombre} por día.", volver);
            if (valores[a] > 0 && permitidos.Count == 0)
                return Error("Todavía no hay servicios para elegir. Pide al gerente que los cree en Productos.", volver);
            for (var i = 0; i < valores[a]; i++)
            {
                var cliente = Campo($"{clave}_cliente_{i}");
                if (cliente == "")
                    return Error($"Escribe el cliente de cada línea de {nombre}.", volver);
                if (cliente.Length > 160)
                    return Error("El nombre del cliente admite hasta 160 caracteres.", volver);
                var servicios = new HashSet<Guid>();
                foreach (var valor in Request.Form[$"{clave}_servicios_{i}"])
                {
                    if (!Guid.TryParse(valor, out var id) || !permitidos.Contains(id))
                        return Error("Uno de los servicios elegidos ya no está disponible.", volver);
                    servicios.Add(id);
                }
                if (servicios.Count == 0)
                    return Error($"Elige al menos un servicio en cada línea de {nombre}.", volver);
                lineas.Add((clave, i, cliente, servicios));
            }
        }

        if (registro is null)
        {
            registro = new RegistroActividad { VendedorId = Usuario.Id, Fecha = dia };
            Db.Actividades.Add(registro);
        }
        foreach (var (a, n) in valores) registro.Asignar(a, n);
        registro.Notas = notas;
        registro.ActualizadoEn = DateTime.UtcNow;

        // Se actualizan las líneas existentes por posición, se agregan las
        // nuevas y se borran las que sobran.
        foreach (var sobrante in registro.Detalles
                     .Where(d => !lineas.Any(l => l.Actividad == d.Actividad && l.Orden == d.Orden)).ToList())
            registro.Detalles.Remove(sobrante);
        foreach (var l in lineas)
        {
            var detalle = registro.Detalles.FirstOrDefault(d => d.Actividad == l.Actividad && d.Orden == l.Orden);
            if (detalle is null)
            {
                // Se marca como nuevo de forma explícita: su Id ya viene
                // asignado y EF lo tomaría como una fila existente.
                detalle = new DetalleActividad { RegistroId = registro.Id, Actividad = l.Actividad, Orden = l.Orden };
                registro.Detalles.Add(detalle);
                Db.DetallesActividad.Add(detalle);
            }
            detalle.Cliente = l.Cliente;
            foreach (var s in detalle.Servicios.Where(s => !l.Servicios.Contains(s.ProductoId)).ToList())
                detalle.Servicios.Remove(s);
            foreach (var id in l.Servicios.Where(id => detalle.Servicios.All(s => s.ProductoId != id)))
            {
                var servicio = new DetalleActividadServicio { DetalleId = detalle.Id, ProductoId = id };
                detalle.Servicios.Add(servicio);
                Db.DetallesActividadServicios.Add(servicio);
            }
        }

        await Db.SaveChangesAsync();
        return Ok("Actividad guardada.", volver);
    }
}
