using System.Text.Encodings.Web;
using System.Text.Unicode;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PulsoComercialAurora.Datos;
using PulsoComercialAurora.Servicios;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

// Base de datos: SQL Server en el servidor. En una Mac de desarrollo, donde no
// hay SQL Server, se puede usar SQLite con BaseDatos:Proveedor = "Sqlite".
var proveedor = config["BaseDatos:Proveedor"] ?? "SqlServer";
var cadena = config.GetConnectionString("Pulso")
    ?? throw new InvalidOperationException(
        "Falta la cadena de conexión ConnectionStrings:Pulso en appsettings.Production.json.");
builder.Services.AddDbContext<PulsoDbContext>(o =>
{
    if (proveedor.Equals("Sqlite", StringComparison.OrdinalIgnoreCase)) o.UseSqlite(cadena);
    else o.UseSqlServer(cadena, sql => sql.EnableRetryOnFailure());
});

// Usuarios y contraseñas propios (ASP.NET Core Identity) guardados en la base.
builder.Services
    .AddIdentityCore<Usuario>(o =>
    {
        o.User.RequireUniqueEmail = true;
        o.Password.RequiredLength = 8;
        o.Password.RequireDigit = false;
        o.Password.RequireLowercase = false;
        o.Password.RequireUppercase = false;
        o.Password.RequireNonAlphanumeric = false;
        o.Lockout.MaxFailedAccessAttempts = 5;
        o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
    })
    .AddEntityFrameworkStores<PulsoDbContext>()
    .AddSignInManager()
    .AddDefaultTokenProviders();
builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
builder.Services.ConfigureApplicationCookie(o =>
{
    o.Cookie.Name = "pulso.sesion";
    o.Cookie.HttpOnly = true;
    o.LoginPath = "/login";
    o.AccessDeniedPath = "/";
    o.ExpireTimeSpan = TimeSpan.FromHours(12);
    o.SlidingExpiration = true;
});

// Las claves que cifran la cookie de sesión se guardan en disco para que las
// sesiones sobrevivan a un reinicio del sitio en IIS.
builder.Services.AddDataProtection()
    .SetApplicationName("PulsoComercialAurora")
    .PersistKeysToFileSystem(new DirectoryInfo(
        config["ClavesSesion:Carpeta"] ?? Path.Combine(builder.Environment.ContentRootPath, "App_Data", "claves")));

// Acentos y eñes tal cual en el HTML, sin convertirlos en entidades.
builder.Services.AddSingleton(HtmlEncoder.Create(UnicodeRanges.All));
builder.Services.AddScoped<ServicioPulso>();
builder.Services.AddRouting(o => o.LowercaseUrls = true);
builder.Services.AddRazorPages(o =>
{
    o.Conventions.AuthorizeFolder("/Vendedor");
    o.Conventions.AuthorizeFolder("/Gerente");
    o.Conventions.AuthorizePage("/CambiarClave");
});

var app = builder.Build();

// Crea o actualiza las tablas al arrancar.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<PulsoDbContext>();
    if (db.Database.IsSqlite()) db.Database.EnsureCreated();
    else if (config.GetValue("BaseDatos:AplicarMigraciones", true)) db.Database.Migrate();
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/error");
    if (config.GetValue("Seguridad:ForzarHttps", true)) app.UseHsts();
}
if (config.GetValue("Seguridad:ForzarHttps", !app.Environment.IsDevelopment()))
    app.UseHttpsRedirection();

app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();
app.MapRazorPages().WithStaticAssets();

app.Run();
