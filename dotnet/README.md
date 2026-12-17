# Pulso Comercial Aurora (.NET)

Versión para Windows Server con IIS y SQL Server: ASP.NET Core 10 (Razor Pages),
Entity Framework Core y ASP.NET Core Identity (usuario y contraseña propios).
Tiene las mismas reglas y pantallas que la versión Next.js de la raíz del
repositorio, más las metas generales con ajuste individual y las notas.

Para instalarla en el servidor, sigue [DESPLIEGUE-IIS.md](DESPLIEGUE-IIS.md).

## Estructura

| Carpeta | Contenido |
|---|---|
| `src/PulsoComercialAurora/Motor` | Motor de semáforos: funciones puras, sin base de datos |
| `src/PulsoComercialAurora/Datos` | Tablas (Entity Framework) y migraciones de SQL Server |
| `src/PulsoComercialAurora/Servicios` | Lecturas de los dashboards, formatos, gráficas SVG y la página base con la sesión |
| `src/PulsoComercialAurora/Pages` | Pantallas: `Vendedor/*`, `Gerente/*`, login y primer arranque |
| `tests/PulsoComercialAurora.Tests` | Pruebas del motor (los mismos casos que la versión TypeScript) y `RutaBaseTests`, que recorre el sitio bajo `/pulso` como en IIS |
| `basedatos/crear-o-actualizar.sql` | Script de las tablas para un administrador de base de datos |
| `basedatos/exportar-desde-supabase.py` | Genera el script T-SQL con los datos de Supabase (sale a `basedatos/datos/`, que no se sube a GitHub) |
| `estilos` | Fuente de `wwwroot/css/app.css` (Tailwind) |

## Permisos

Supabase protegía los datos con permisos por fila. Aquí lo hace el servidor web:

- `PaginaBase` vuelve a leer al usuario en cada petición. Si lo desactivaron
  o le cambiaron el rol, lo nota de inmediato.
- Las páginas de `Vendedor/*` solo leen y escriben filas con `VendedorId` del
  usuario conectado.
- Las páginas de `Gerente/*` exigen el rol gerente.

## Desarrollo en una Mac

No hay SQL Server en macOS, así que en desarrollo se usa SQLite
(`appsettings.Development.json`), con el archivo en `App_Data/`.

```bash
cd dotnet
dotnet test
dotnet run --project src/PulsoComercialAurora
```

**Si cambias el modelo de datos**, genera la migración de SQL Server y el script:

```bash
dotnet ef migrations add NombreDelCambio --project src/PulsoComercialAurora -o Datos/Migraciones
dotnet ef migrations script --idempotent --project src/PulsoComercialAurora -o basedatos/crear-o-actualizar.sql
```

**Si agregas clases de Tailwind nuevas en las vistas**, vuelve a compilar el CSS.
Requiere Node, pero solo en tu equipo:

```bash
cd dotnet/estilos && npm install && npm run compilar
```

## Publicar

En el servidor: Visual Studio 2026 → clic derecho en el proyecto → Publicar →
perfil **IIS** (`Properties/PublishProfiles/IIS.pubxml`). Detalle en
[DESPLIEGUE-IIS.md](DESPLIEGUE-IIS.md).

## Traspasar los datos de Supabase

Desde la raíz del repositorio, con `.env.local` presente:

```bash
python3 dotnet/basedatos/exportar-desde-supabase.py
```

Genera `basedatos/datos/base-completa-con-datos.sql` (tablas + datos) e
`importar-datos-supabase.sql` (solo datos). Tienen datos reales: no se suben a
GitHub. Los usuarios llegan sin contraseña; el primer arranque deja ponerle
contraseña al gerente y él asigna las demás desde Usuarios.

## Paquete automático

GitHub Actions (`.github/workflows/dotnet-iis.yml`) compila, prueba y deja el
paquete `pulso-iis` en cada cambio dentro de `dotnet/`.

Para generarlo a mano:

```bash
dotnet publish src/PulsoComercialAurora -c Release -o publicar
```
