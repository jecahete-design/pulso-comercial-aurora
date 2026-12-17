using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace PulsoComercialAurora.Datos;

// Esquema de SQL Server. Las reglas que en Supabase eran permisos por fila
// (cada vendedor ve solo lo suyo) se aplican en el servidor web, en cada página.
public class PulsoDbContext(DbContextOptions<PulsoDbContext> options)
    : IdentityDbContext<Usuario, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<Producto> Productos => Set<Producto>();
    public DbSet<RegistroActividad> Actividades => Set<RegistroActividad>();
    public DbSet<DetalleActividad> DetallesActividad => Set<DetalleActividad>();
    public DbSet<DetalleActividadServicio> DetallesActividadServicios => Set<DetalleActividadServicio>();
    public DbSet<Venta> Ventas => Set<Venta>();
    public DbSet<MetaGeneralVentas> MetasGeneralesVentas => Set<MetaGeneralVentas>();
    public DbSet<MetaGeneralActividad> MetasGeneralesActividad => Set<MetaGeneralActividad>();
    public DbSet<AjusteMetaVentas> AjustesMetaVentas => Set<AjusteMetaVentas>();
    public DbSet<AjusteMetaActividad> AjustesMetaActividad => Set<AjusteMetaActividad>();
    public DbSet<Configuracion> Configuracion => Set<Configuracion>();

    const string ListaActividades =
        "'llamadas','reuniones','visitas','propuestas','seguimientos','prospectos'";

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);

        b.Entity<Usuario>(e =>
        {
            e.ToTable("Usuarios", t => t.HasCheckConstraint("CK_Usuarios_Rol", "[Rol] IN ('gerente','vendedor')"));
            e.Property(u => u.Nombre).HasMaxLength(120).IsRequired();
            e.Property(u => u.Rol).HasMaxLength(20).IsRequired();
        });

        b.Entity<Producto>(e =>
        {
            e.ToTable("Productos");
            e.Property(p => p.Nombre).HasMaxLength(120).IsRequired();
            e.HasIndex(p => p.Nombre).IsUnique();
        });

        b.Entity<RegistroActividad>(e =>
        {
            e.ToTable("Actividades", t =>
            {
                foreach (var c in new[] { "Llamadas", "Reuniones", "Visitas", "Propuestas", "Seguimientos", "Prospectos" })
                    t.HasCheckConstraint($"CK_Actividades_{c}", $"[{c}] >= 0");
            });
            e.HasIndex(a => new { a.VendedorId, a.Fecha }).IsUnique();
            e.HasOne<Usuario>().WithMany().HasForeignKey(a => a.VendedorId).OnDelete(DeleteBehavior.Restrict);
            e.Property(a => a.NotasJson).HasColumnName("Notas").IsRequired();
            e.Ignore(a => a.Notas);
        });

        b.Entity<DetalleActividad>(e =>
        {
            e.ToTable("DetallesActividad", t =>
                t.HasCheckConstraint("CK_DetallesActividad_Actividad", "[Actividad] IN ('reuniones','propuestas')"));
            e.Property(d => d.Actividad).HasMaxLength(20).IsRequired();
            e.Property(d => d.Cliente).HasMaxLength(160).IsRequired();
            e.HasIndex(d => new { d.RegistroId, d.Actividad, d.Orden }).IsUnique();
            e.HasOne<RegistroActividad>().WithMany(r => r.Detalles).HasForeignKey(d => d.RegistroId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<DetalleActividadServicio>(e =>
        {
            e.ToTable("DetallesActividadServicios");
            e.HasKey(s => new { s.DetalleId, s.ProductoId });
            e.HasOne<DetalleActividad>().WithMany(d => d.Servicios).HasForeignKey(s => s.DetalleId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(s => s.Producto).WithMany().HasForeignKey(s => s.ProductoId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Venta>(e =>
        {
            e.ToTable("Ventas", t => t.HasCheckConstraint("CK_Ventas_Monto", "[Monto] > 0"));
            e.Property(v => v.Cliente).HasMaxLength(160).IsRequired();
            e.Property(v => v.Monto).HasPrecision(12, 2);
            e.Property(v => v.Notas).HasMaxLength(500);
            e.HasIndex(v => new { v.VendedorId, v.Fecha });
            e.HasOne<Usuario>().WithMany().HasForeignKey(v => v.VendedorId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(v => v.Producto).WithMany().HasForeignKey(v => v.ProductoId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<MetaGeneralVentas>(e =>
        {
            e.ToTable("MetasGeneralesVentas", t => t.HasCheckConstraint("CK_MetasGeneralesVentas_Monto", "[Monto] > 0"));
            e.HasKey(m => new { m.Anio, m.Mes });
            e.Property(m => m.Monto).HasPrecision(12, 2);
        });

        b.Entity<MetaGeneralActividad>(e =>
        {
            e.ToTable("MetasGeneralesActividad", t =>
            {
                t.HasCheckConstraint("CK_MetasGeneralesActividad_Meta", "[MetaDiaria] > 0");
                t.HasCheckConstraint("CK_MetasGeneralesActividad_Actividad", $"[Actividad] IN ({ListaActividades})");
            });
            e.HasKey(m => new { m.Anio, m.Mes, m.Actividad });
            e.Property(m => m.Actividad).HasMaxLength(20);
        });

        b.Entity<AjusteMetaVentas>(e =>
        {
            e.ToTable("AjustesMetaVentas", t => t.HasCheckConstraint("CK_AjustesMetaVentas_Incremento", "[Incremento] > 0"));
            e.HasKey(m => new { m.VendedorId, m.Anio, m.Mes });
            e.Property(m => m.Incremento).HasPrecision(12, 2);
            e.HasOne<Usuario>().WithMany().HasForeignKey(m => m.VendedorId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<AjusteMetaActividad>(e =>
        {
            e.ToTable("AjustesMetaActividad", t =>
            {
                t.HasCheckConstraint("CK_AjustesMetaActividad_Incremento", "[IncrementoDiario] > 0");
                t.HasCheckConstraint("CK_AjustesMetaActividad_Actividad", $"[Actividad] IN ({ListaActividades})");
            });
            e.HasKey(m => new { m.VendedorId, m.Anio, m.Mes, m.Actividad });
            e.Property(m => m.Actividad).HasMaxLength(20);
            e.HasOne<Usuario>().WithMany().HasForeignKey(m => m.VendedorId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Configuracion>(e =>
        {
            e.ToTable("Configuracion", t => t.HasCheckConstraint("CK_Configuracion_Unica", "[Id] = 1"));
            e.Property(c => c.Id).ValueGeneratedNever();
            e.Property(c => c.DiasLaborales).HasMaxLength(20);
            e.Property(c => c.ZonaHoraria).HasMaxLength(64);
            e.Property(c => c.Moneda).HasMaxLength(3);
            e.Ignore(c => c.ListaDiasLaborales);
            e.HasData(new Configuracion());
        });
    }
}

// Lo usa "dotnet ef" para generar las migraciones de SQL Server sin conectarse.
public class FabricaDisenio : IDesignTimeDbContextFactory<PulsoDbContext>
{
    public PulsoDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<PulsoDbContext>()
            .UseSqlServer("Server=.;Database=PulsoComercialAurora;Trusted_Connection=True;TrustServerCertificate=True")
            .Options);
}
