using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.TestHost;
using Xunit.Abstractions;

namespace PulsoComercialAurora.Tests;

// En el servidor, Pulso es una subaplicación de IIS: todo vive bajo /pulso
// (https://demo.ebicorp.tech/pulso, ver BUG-001 / PR #4). Esta prueba levanta la
// aplicación con esa ruta base y recorre los flujos principales. Falla si una
// redirección, enlace, formulario, estilo o script apunta a la raíz del dominio.
// Regla para cambios futuros: usar RedirectToPage / asp-page, nunca rutas "/...".
public class RutaBaseTests(ITestOutputHelper salida)
{
    const string Base = "/pulso";
    class ConRutaBase : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.UsePathBase(Base);
            next(app);
        };
    }

    [Fact]
    public async Task Todo_el_flujo_conserva_pulso()
    {
        var carpeta = Directory.CreateTempSubdirectory("pulso-rutabase-").FullName;
        var db = Path.Combine(carpeta, "pulso.db");
        await using var fabrica = new WebApplicationFactory<PulsoComercialAurora.Datos.PulsoDbContext>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Development");
            b.UseSetting("BaseDatos:Proveedor", "Sqlite");
            b.UseSetting("ConnectionStrings:Pulso", $"Data Source={db}");
            b.UseSetting("ClavesSesion:Carpeta", Path.Combine(carpeta, "claves"));
            b.ConfigureServices(s => s.AddTransient<IStartupFilter, ConRutaBase>());
        });
        var errores = new List<string>();
        HttpClient Cliente() => fabrica.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });

        void Revisar(string pagina, string html)
        {
            foreach (Match m in Regex.Matches(html, "(?:href|action|src)=\"([^\"]*)\""))
            {
                var url = WebUtility.HtmlDecode(m.Groups[1].Value);
                if (url.StartsWith("/") && !url.StartsWith(Base + "/") && url != Base)
                    errores.Add($"{pagina}: {m.Value}");
            }
        }
        async Task<(HttpStatusCode, string?, string)> Get(HttpClient c, string url)
        {
            var r = await c.GetAsync(url);
            var html = await r.Content.ReadAsStringAsync();
            if (r.StatusCode == HttpStatusCode.OK) Revisar(url, html);
            return (r.StatusCode, r.Headers.Location?.OriginalString, html);
        }
        static string Token(string html) =>
            Regex.Match(html, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value;
        static string Accion(string html, string contiene) =>
            WebUtility.HtmlDecode(Regex.Matches(html, "<form[^>]*action=\"([^\"]*)\"").Select(m => m.Groups[1].Value).First(a => a.Contains(contiene, StringComparison.OrdinalIgnoreCase)));
        async Task<string?> Post(HttpClient c, string desde, string accion, List<KeyValuePair<string, string>> datos)
        {
            var (_, _, html) = await Get(c, desde);
            var url = accion.StartsWith("/") ? accion : Accion(html, accion);
            datos.Add(new("__RequestVerificationToken", Token(html)));
            var r = await c.PostAsync(url, new FormUrlEncodedContent(datos));
            var destino = r.Headers.Location?.OriginalString;
            salida.WriteLine($"POST {url} -> {(int)r.StatusCode} {destino}");
            if (destino is not null && destino.StartsWith("http") && Uri.TryCreate(destino, UriKind.Absolute, out var abs)) destino = abs.PathAndQuery;
            if (destino is not null && !destino.StartsWith(Base + "/") && destino != Base) errores.Add($"POST {url} redirige a {destino}");
            return destino;
        }
        void EsperaLocation(string paso, string? real, string esperado)
        {
            salida.WriteLine($"{paso}: {real}");
            var ruta = real is not null && real.StartsWith("http") && Uri.TryCreate(real, UriKind.Absolute, out var abs) ? abs.PathAndQuery : real;
            if (ruta is null || !ruta.StartsWith(esperado, StringComparison.OrdinalIgnoreCase)) errores.Add($"{paso}: esperaba {esperado}, llegó {real}");
        }
        static List<KeyValuePair<string, string>> F(params (string, string)[] p) => p.Select(x => new KeyValuePair<string, string>(x.Item1, x.Item2)).ToList();

        var g = Cliente();
        var (_, loc, _) = await Get(g, Base + "/");
        EsperaLocation("1 primer acceso", loc, Base + "/configuracioninicial");
        EsperaLocation("2 alta gerente", await Post(g, Base + "/configuracioninicial", Base + "/configuracioninicial",
            F(("nombre", "Gerente"), ("correo", "gerente@pulso.test"), ("clave", "ClaveSegura123"))), Base + "/gerente");
        foreach (var n in new[] { "Consultoría", "Soporte" })
            await Post(g, Base + "/gerente/productos", "handler=Crear", F(("nombre", n)));
        await Post(g, Base + "/gerente/usuarios", "handler=Crear",
            F(("nombre", "Ana"), ("correo", "ana@pulso.test"), ("rol", "vendedor"), ("clave", "Temporal123")));
        foreach (var p in new[] { "/gerente", "/gerente/metas", "/gerente/productos", "/gerente/usuarios", "/cambiarclave" })
            await Get(g, Base + p);

        var a = Cliente();
        var (_, protegida, _) = await Get(a, Base + "/vendedor/actividad");
        EsperaLocation("3 sin sesión", protegida, Base + "/login");
        EsperaLocation("4 login vendedora", await Post(a, Base + "/login", Base + "/login",
            F(("correo", "ana@pulso.test"), ("clave", "Temporal123"))), Base + "/vendedor");
        var (_, _, form) = await Get(a, Base + "/vendedor/actividad?fecha=2026-12-14");
        var servicios = Regex.Matches(form, "name=\"reuniones_servicios___i__\" value=\"([^\"]+)\"").Select(m => m.Groups[1].Value).ToList();
        var basico = F(("fecha", "2026-12-14"), ("llamadas", "3"), ("visitas", "0"), ("seguimientos", "0"), ("prospectos", "0"), ("reuniones", "1"), ("propuestas", "1"));
        var conError = basico.Concat(F(("reuniones_cliente_0", "Banco Uno"), ("reuniones_servicios_0", servicios[0]))).ToList();
        EsperaLocation("5 actividad con error (falta propuesta)", await Post(a, Base + "/vendedor/actividad?fecha=2026-12-14", Base + "/vendedor/actividad", conError),
            Base + "/vendedor/actividad?fecha=2026-12-14");
        var completo = basico.Concat(F(("reuniones_cliente_0", "Banco Uno"), ("reuniones_servicios_0", servicios[0]),
            ("propuestas_cliente_0", "Farmacia Sol"), ("propuestas_servicios_0", servicios[1]))).ToList();
        EsperaLocation("6 actividad guardada", await Post(a, Base + "/vendedor/actividad?fecha=2026-12-14", Base + "/vendedor/actividad", completo),
            Base + "/vendedor/actividad?fecha=2026-12-14");
        var (_, _, guardado) = await Get(a, Base + "/vendedor/actividad?fecha=2026-12-14");
        if (!guardado.Contains("Actividad guardada") || !guardado.Contains("value=\"Farmacia Sol\"")) errores.Add("6: no se ve lo guardado");
        foreach (var p in new[] { "/vendedor", "/vendedor/ventas", "/vendedor/desempeno" }) await Get(a, Base + p);
        var (_, locAjeno, _) = await Get(a, Base + "/gerente");
        EsperaLocation("7 vendedora pide /gerente", locAjeno, Base + "/vendedor");

        var (_, _, equipo) = await Get(g, Base + "/gerente?periodo=2026-12");
        var detalle = WebUtility.HtmlDecode(Regex.Match(equipo, "href=\"(/pulso/gerente/vendedores/[^\"]+)\"").Groups[1].Value);
        var (_, _, det) = await Get(g, detalle);
        if (!det.Contains("Reuniones y propuestas") || !det.Contains("Farmacia Sol")) errores.Add("8: el gerente no ve la tabla de clientes");
        salida.WriteLine($"8 detalle: {detalle}");
        EsperaLocation("9 cerrar sesión", await Post(a, Base + "/vendedor", "salir", new()), Base + "/login");
        var (_, trasSalir, _) = await Get(a, Base + "/vendedor");
        EsperaLocation("10 tras cerrar sesión pide login", trasSalir, Base + "/login");

        foreach (var e in errores) salida.WriteLine("ERROR " + e);
        Assert.Empty(errores);
    }
}
