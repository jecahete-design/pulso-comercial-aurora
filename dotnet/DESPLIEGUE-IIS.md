# Instalar Pulso Comercial Aurora en un servidor Windows con IIS y SQL Server

Guía paso a paso para la máquina virtual de Azure. Necesitas acceso de
administrador al servidor (Escritorio remoto) y a SQL Server.

## 0. Qué vas a instalar

| Pieza | Para qué |
|---|---|
| IIS | Servidor web de Windows |
| .NET 10 Hosting Bundle | Permite que IIS ejecute la aplicación |
| SQL Server (en la VM) **o** Azure SQL Database | Base de datos |
| Paquete `pulso-iis` | La aplicación ya compilada |

## 1. Preparar el servidor

1. **Activar IIS.** En *Administrador del servidor → Agregar roles y características*,
   marca **Servidor web (IIS)**.
2. **Instalar el .NET 10 Hosting Bundle.** Descárgalo desde la página oficial de
   Microsoft (*dotnet.microsoft.com → .NET 10 → ASP.NET Core Runtime → Windows →
   Hosting Bundle*) e instálalo.
3. **Reiniciar IIS.** Abre *Símbolo del sistema* como administrador y ejecuta
   `iisreset`.

## 2. Crear la base de datos

Crea una base vacía llamada `PulsoComercialAurora`. Las tablas las crea la
aplicación la primera vez que arranca.

**Opción A: SQL Server en la misma VM (inicio de sesión de Windows).**
En SQL Server Management Studio ejecuta, después de crear el sitio del paso 3:

```sql
CREATE DATABASE PulsoComercialAurora;
GO
CREATE LOGIN [IIS APPPOOL\PulsoComercialAurora] FROM WINDOWS;
GO
USE PulsoComercialAurora;
CREATE USER [IIS APPPOOL\PulsoComercialAurora] FOR LOGIN [IIS APPPOOL\PulsoComercialAurora];
ALTER ROLE db_owner ADD MEMBER [IIS APPPOOL\PulsoComercialAurora];
```

Cadena de conexión:
`Server=localhost;Database=PulsoComercialAurora;Trusted_Connection=True;TrustServerCertificate=True`

**Opción B: Azure SQL Database o SQL Server en otra máquina (usuario y contraseña).**

```sql
-- En la base master
CREATE LOGIN pulso_app WITH PASSWORD = 'UNA-CONTRASEÑA-LARGA';
-- En la base PulsoComercialAurora
CREATE USER pulso_app FOR LOGIN pulso_app;
ALTER ROLE db_owner ADD MEMBER pulso_app;
```

Cadena de conexión:
`Server=tcp:SERVIDOR.database.windows.net,1433;Database=PulsoComercialAurora;User Id=pulso_app;Password=UNA-CONTRASEÑA-LARGA;Encrypt=True`

En Azure SQL, permite el acceso desde la VM en *Redes* del servidor SQL.

> Si prefieres que un administrador de base de datos cree las tablas en vez de
> la aplicación, ejecuta `basedatos/crear-o-actualizar.sql` y pon
> `"AplicarMigraciones": false` en el archivo del paso 4. En ese caso el usuario
> de la aplicación solo necesita `db_datareader` y `db_datawriter`.

## 3. Crear el sitio en IIS

1. Copia el contenido del paquete `pulso-iis` a `C:\inetpub\PulsoComercialAurora`.
   El paquete se descarga desde GitHub: *Actions → .NET para IIS → la última
   ejecución → Artifacts → pulso-iis*.
2. En el *Administrador de IIS*:
   - **Grupos de aplicaciones → Agregar**: nombre `PulsoComercialAurora`,
     versión de .NET CLR **Sin código administrado**.
   - **Sitios → Agregar sitio web**: nombre `PulsoComercialAurora`, grupo
     `PulsoComercialAurora`, ruta `C:\inetpub\PulsoComercialAurora`, y el enlace
     (puerto 443 con tu certificado, o 80 mientras pruebas).
3. Da permiso de escritura en la carpeta de datos, donde la aplicación guarda las
   claves que mantienen abiertas las sesiones:

   ```bat
   mkdir C:\inetpub\PulsoComercialAurora\App_Data
   icacls C:\inetpub\PulsoComercialAurora\App_Data /grant "IIS AppPool\PulsoComercialAurora:(OI)(CI)M"
   ```

## 4. Configurar la conexión

En `C:\inetpub\PulsoComercialAurora` crea el archivo `appsettings.Production.json`
(usa `appsettings.Production.ejemplo.json` del repositorio como guía):

```json
{
  "ConnectionStrings": {
    "Pulso": "LA CADENA DE CONEXIÓN DEL PASO 2"
  },
  "Seguridad": {
    "ForzarHttps": true
  }
}
```

Este archivo tiene la contraseña de la base: no lo subas a GitHub ni lo compartas.
Mientras pruebes solo con `http://` (sin certificado), pon `"ForzarHttps": false`.

## 5. Primer arranque

1. Abre el sitio en el navegador. La aplicación crea las tablas y muestra
   **Bienvenido a Pulso Comercial Aurora**.
2. Crea la cuenta del **gerente**. Esa pantalla desaparece en cuanto existe el
   primer usuario.
3. Entra a **Usuarios** y crea a los Desarrolladores de Negocios con una
   contraseña temporal. Cada persona la cambia desde su nombre, arriba a la derecha.
4. Crea los **Productos** y carga las **Metas** del mes.

## 6. Actualizar a una versión nueva

1. Descarga el paquete `pulso-iis` más reciente desde GitHub Actions.
2. Detén el sitio en IIS, o crea un archivo `app_offline.htm` en la carpeta.
3. Copia los archivos nuevos encima. No borres `appsettings.Production.json`
   ni la carpeta `App_Data`.
4. Inicia el sitio. Si la versión trae cambios de tablas, se aplican solos al
   arrancar.

## Si algo falla

- **Error 500.19 o 500.30 al abrir el sitio**: falta el Hosting Bundle, o
  instalaste IIS después del Hosting Bundle (reinstálalo y ejecuta `iisreset`).
- **Para ver el error real**: en `web.config` cambia `stdoutLogEnabled="false"`
  por `"true"`, crea la carpeta `logs` con el mismo permiso que `App_Data` y
  revisa el archivo que aparece ahí. Vuelve a ponerlo en `false` al terminar.
- **No conecta con la base**: revisa la cadena de conexión y, en Azure SQL, las
  reglas de red.
- **Se cierran las sesiones al reiniciar**: falta el permiso de escritura en
  `App_Data` (paso 3.3).
