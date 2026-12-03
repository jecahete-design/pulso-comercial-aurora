using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PulsoComercialAurora.Datos;
using PulsoComercialAurora.Motor;

namespace PulsoComercialAurora.Pages.Vendedor;

// Un registro por vendedor y día con el total de cada actividad. Si ya existe
// para esa fecha, se reemplaza. No se aceptan días futuros.
public class ActividadModel : PaginaVendedor
{
    public DateOnly Hoy { get; private set; }
    public DateOnly Fecha { get; private set; }
    public RegistroActividad? Registro { get; private set; }

    public async Task OnGetAsync(string? fecha)
    {
        Hoy = await Pulso.HoyAsync();
        Fecha = Fechas.EsFecha(fecha, out var f) && f <= Hoy ? f : Hoy;
        Registro = await Db.Actividades.AsNoTracking()
            .FirstOrDefaultAsync(a => a.VendedorId == Usuario.Id && a.Fecha == Fecha);
    }

    public async Task<IActionResult> OnPostAsync(string? fecha)
    {
        var hoy = await Pulso.HoyAsync();
        if (!Fechas.EsFecha(fecha, out var dia)) return Error("Elige una fecha válida.");
        var volver = $"/vendedor/actividad?fecha={Fechas.Iso(dia)}";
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

        var registro = await Db.Actividades.FirstOrDefaultAsync(a => a.VendedorId == Usuario.Id && a.Fecha == dia);
        if (registro is null)
        {
            registro = new RegistroActividad { VendedorId = Usuario.Id, Fecha = dia };
            Db.Actividades.Add(registro);
        }
        foreach (var (a, n) in valores) registro.Asignar(a, n);
        registro.Notas = notas;
        registro.ActualizadoEn = DateTime.UtcNow;
        await Db.SaveChangesAsync();
        return Ok("Actividad guardada.", volver);
    }
}
