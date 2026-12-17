using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using PulsoComercialAurora.Motor;

namespace PulsoComercialAurora.Datos;

public static class Roles
{
    public const string Gerente = "gerente";
    public const string Vendedor = "vendedor";

    // Nombre que ve el usuario. En la base de datos el rol sigue siendo "vendedor".
    public static string Nombre(string rol) =>
        rol == Gerente ? "Gerente" : "Desarrollador de Negocios";
}

// Usuario de ASP.NET Core Identity con los datos del perfil. El gerente solo
// supervisa; el vendedor (Desarrollador de Negocios) registra su actividad.
public class Usuario : IdentityUser<Guid>
{
    public string Nombre { get; set; } = "";
    public string Rol { get; set; } = Roles.Vendedor;
    public bool Activo { get; set; } = true;
    public DateTime CreadoEn { get; set; } = DateTime.UtcNow;
}

public class Producto
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Nombre { get; set; } = "";
    public bool Activo { get; set; } = true;
    public DateTime CreadoEn { get; set; } = DateTime.UtcNow;
}

// Un registro por vendedor y día con las cantidades acumuladas del día y una
// nota opcional por actividad.
public class RegistroActividad
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid VendedorId { get; set; }
    public DateOnly Fecha { get; set; }
    public int Llamadas { get; set; }
    public int Reuniones { get; set; }
    public int Visitas { get; set; }
    public int Propuestas { get; set; }
    public int Seguimientos { get; set; }
    public int Prospectos { get; set; }
    public string NotasJson { get; set; } = "{}";
    public DateTime ActualizadoEn { get; set; } = DateTime.UtcNow;
    public List<DetalleActividad> Detalles { get; set; } = [];

    public int Valor(Actividad a) => a switch
    {
        Actividad.Llamadas => Llamadas,
        Actividad.Reuniones => Reuniones,
        Actividad.Visitas => Visitas,
        Actividad.Propuestas => Propuestas,
        Actividad.Seguimientos => Seguimientos,
        _ => Prospectos,
    };

    public void Asignar(Actividad a, int valor)
    {
        switch (a)
        {
            case Actividad.Llamadas: Llamadas = valor; break;
            case Actividad.Reuniones: Reuniones = valor; break;
            case Actividad.Visitas: Visitas = valor; break;
            case Actividad.Propuestas: Propuestas = valor; break;
            case Actividad.Seguimientos: Seguimientos = valor; break;
            default: Prospectos = valor; break;
        }
    }

    public Dictionary<string, string> Notas
    {
        get
        {
            try { return JsonSerializer.Deserialize<Dictionary<string, string>>(NotasJson) ?? []; }
            catch (JsonException) { return []; }
        }
        set => NotasJson = JsonSerializer.Serialize(value);
    }

    public FilaActividad AFila() => new()
    {
        Fecha = Fecha,
        Valores = Pulso.Actividades.Select(Valor).ToArray(),
    };
}

// Cada reunión y cada propuesta del día: cliente y servicios ofrecidos.
// Hay tantas filas como la cantidad registrada para esa actividad.
public class DetalleActividad
{
    // Actividades que piden cliente y servicios.
    public static readonly Motor.Actividad[] ConDetalle = [Motor.Actividad.Reuniones, Motor.Actividad.Propuestas];

    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RegistroId { get; set; }
    public string Actividad { get; set; } = ""; // "reuniones" o "propuestas"
    public int Orden { get; set; }
    public string Cliente { get; set; } = "";
    public List<DetalleActividadServicio> Servicios { get; set; } = [];
}

public class DetalleActividadServicio
{
    public Guid DetalleId { get; set; }
    public Guid ProductoId { get; set; }
    public Producto? Producto { get; set; }
}

public class Venta
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid VendedorId { get; set; }
    public DateOnly Fecha { get; set; }
    public string Cliente { get; set; } = "";
    public Guid ProductoId { get; set; }
    public Producto? Producto { get; set; }
    public decimal Monto { get; set; }
    public string? Notas { get; set; }
    public DateTime CreadoEn { get; set; } = DateTime.UtcNow;
}

// Metas generales del período: aplican a todos los Desarrolladores de Negocios.
public class MetaGeneralVentas
{
    public int Anio { get; set; }
    public int Mes { get; set; }
    public decimal Monto { get; set; }
}

public class MetaGeneralActividad
{
    public int Anio { get; set; }
    public int Mes { get; set; }
    public string Actividad { get; set; } = "";
    public int MetaDiaria { get; set; }
}

// Incremento sobre la meta general para una persona en un período.
public class AjusteMetaVentas
{
    public Guid VendedorId { get; set; }
    public int Anio { get; set; }
    public int Mes { get; set; }
    public decimal Incremento { get; set; }
}

public class AjusteMetaActividad
{
    public Guid VendedorId { get; set; }
    public int Anio { get; set; }
    public int Mes { get; set; }
    public string Actividad { get; set; } = "";
    public int IncrementoDiario { get; set; }
}

// Fila única con los parámetros globales del equipo.
public class Configuracion
{
    public int Id { get; set; } = 1;
    public string DiasLaborales { get; set; } = "1,2,3,4,5"; // ISO: 1 = lunes … 7 = domingo
    public string ZonaHoraria { get; set; } = "America/Panama";
    public string Moneda { get; set; } = "USD";
    public int HorasJornada { get; set; } = 8;

    public int[] ListaDiasLaborales =>
        DiasLaborales.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToArray();
}
