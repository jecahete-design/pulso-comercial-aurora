# Instalar Pulso Comercial Aurora en un servidor Windows con IIS y SQL Server

Guía paso a paso para la máquina virtual de Azure. El código se descarga de
GitHub, se compila en el servidor con Visual Studio y se publica en IIS.
Necesitas acceso de administrador al servidor (Escritorio remoto) y a SQL Server.

## 0. Qué vas a instalar

| Pieza | Para qué |
|---|---|
| Git | Descargar el código desde GitHub (`git clone` / `git pull`) |
| Visual Studio 2026 con la carga **Desarrollo de ASP.NET y web** | Compilar y publicar (incluye el SDK de .NET 10) |
| IIS | Servidor web de Windows |
| .NET 10 Hosting Bundle | Permite que IIS ejecute la aplicación |
| SQL Server (en la VM) **o** Azure SQL Database | Base de datos |

> Visual Studio 2022 no compila .NET 10: se necesita Visual Studio 2026
> (versión 18) o superior. Sirve la edición Community.

## 1. Preparar el servidor

1. **Activar IIS.** En *Administrador del servidor → Agregar roles y características*,
   marca **Servidor web (IIS)**.
2. **Instalar el .NET 10 Hosting Bundle** *después* de IIS. Descárgalo desde la
   página oficial de Microsoft (*dotnet.microsoft.com → .NET 10 → ASP.NET Core
   Runtime → Windows → Hosting Bundle*) e instálalo. Usa la versión **10.0.16 o
   posterior**: las anteriores tienen fallas de seguridad publicadas
   (CVE-2026-133289 y CVE-2026-136581). Mantenlo al día con Windows Update o
   reinstalando la versión más reciente cada mes.
3. **Reiniciar IIS.** Abre *Símbolo del sistema* como administrador y ejecuta
   `iisreset`.
4. **Instalar Git y Visual Studio 2026** (carga de trabajo *Desarrollo de ASP.NET y web*).

## 2. Descargar el código

```bat
cd C:\fuentes
git clone https://github.com/jecahete-design/pulso-comercial-aurora.git
cd pulso-comercial-aurora
git checkout dotnet-iis-sqlserver
```

Cuando la rama se una a `main`, usa `main`. Para traer cambios después:
`git pull`.

## 3. Crear la base de datos

Crea una base vacía llamada `PulsoComercialAurora`.

**Opción A: SQL Server en la misma VM (inicio de sesión de Windows).**
En SQL Server Management Studio (SSMS) ejecuta, después de crear el grupo de
aplicaciones del paso 5:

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

## 4. Crear las tablas e importar los datos de Supabase

Hay dos archivos. Los dos los entrega quien generó la exportación; **no están
en GitHub** porque tienen datos reales (nombres, correos, clientes, montos).
Cópialos al servidor por Escritorio remoto.

| Archivo | Cuándo usarlo |
|---|---|
| `base-completa-con-datos.sql` | Base vacía: crea las tablas **y** carga los datos. Es el camino normal. |
| `importar-datos-supabase.sql` | Las tablas ya existen (el sitio ya arrancó una vez): solo carga los datos. |

1. En SSMS conéctate al servidor, elige la base `PulsoComercialAurora`,
   abre el archivo y presiona **Ejecutar**.
2. Al final aparece *Importación terminada.* con el número de filas cargadas.
   Si algo falla no se carga nada (es una sola transacción); corrige y vuelve
   a ejecutar. Se puede ejecutar más de una vez sin duplicar datos.

Sobre las cuentas importadas:

- Llegan **sin contraseña** (Supabase no las entrega). La primera vez que
  abras el sitio aparecerá la pantalla para ponerle contraseña al **gerente**:
  escribe el mismo correo que tenía en Supabase.
- Después, en **Usuarios**, cada Desarrollador de Negocios aparece con la marca
  *Sin contraseña*. Asígnale una temporal con **Nueva contraseña**; cada persona
  la cambia desde su nombre, arriba a la derecha.
- Las metas por persona de Supabase se convierten a metas generales (la menor
  del equipo) más un ajuste individual por la diferencia.

Si no vas a importar datos, no ejecutes nada: la aplicación crea las tablas
sola la primera vez que arranca. Si prefieres que un administrador de base de
datos cree las tablas, que ejecute `dotnet/basedatos/crear-o-actualizar.sql`
(está en GitHub y no tiene datos).

## 5. Crear el sitio en IIS

1. Crea la carpeta `C:\inetpub\PulsoComercialAurora`.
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

## 6. Configurar la conexión

En `C:\inetpub\PulsoComercialAurora` crea el archivo `appsettings.Production.json`
(usa `dotnet/src/PulsoComercialAurora/appsettings.Production.ejemplo.json` como guía):

```json
{
  "ConnectionStrings": {
    "Pulso": "LA CADENA DE CONEXIÓN DEL PASO 3"
  },
  "Seguridad": {
    "ForzarHttps": true
  }
}
```

Este archivo tiene la contraseña de la base: no lo subas a GitHub ni lo compartas.
Mientras pruebes solo con `http://` (sin certificado), pon `"ForzarHttps": false`.

Si un administrador creó las tablas con un script y el usuario de la aplicación
solo tiene `db_datareader` y `db_datawriter`, agrega también
`"BaseDatos": { "AplicarMigraciones": false }`.

## 7. Compilar y publicar con Visual Studio

1. Abre `C:\fuentes\pulso-comercial-aurora\dotnet\PulsoComercialAurora.slnx`.
2. **Compilar → Compilar solución.** La primera vez descarga los paquetes NuGet
   (necesita Internet).
3. Opcional: **Prueba → Ejecutar todas las pruebas** (34 pruebas: 33 del motor de semáforos y 1 que recorre el sitio bajo `/pulso`).
4. Detén el sitio en IIS (o crea un archivo `app_offline.htm` en
   `C:\inetpub\PulsoComercialAurora`): mientras corre, los archivos están en uso.
5. En el *Explorador de soluciones*, clic derecho en **PulsoComercialAurora →
   Publicar**, elige el perfil **IIS** y presiona **Publicar**. Copia la aplicación a
   `C:\inetpub\PulsoComercialAurora` sin tocar `appsettings.Production.json`
   ni `App_Data`.
6. Inicia el sitio (o borra `app_offline.htm`).

Sin Visual Studio, lo mismo desde una terminal en `C:\fuentes\pulso-comercial-aurora\dotnet`:

```bat
dotnet publish src\PulsoComercialAurora -p:PublishProfile=IIS
```

## 8. Primer arranque

1. Abre el sitio en el navegador.
   - **Con datos importados:** aparece la pantalla para ponerle contraseña al
     gerente (paso 4).
   - **Sin datos:** aparece **Bienvenido a Pulso Comercial Aurora** para crear
     la cuenta del gerente.
2. Esa pantalla desaparece en cuanto el gerente tiene contraseña. Hazlo apenas
   publiques: mientras esté abierta, cualquiera que llegue al sitio podría usarla.
3. En **Usuarios** asigna o crea las cuentas de los Desarrolladores de Negocios.
4. Revisa **Productos** y **Metas** del mes.

## 9. Actualizar a una versión nueva

1. `git pull` en `C:\fuentes\pulso-comercial-aurora`.
2. Repite el paso 7 (compilar, detener el sitio, publicar, iniciar).
3. Si la versión trae cambios de tablas, se aplican solos al arrancar.

## Si algo falla

- **Error 500.19 o 500.30 al abrir el sitio**: falta el Hosting Bundle, o
  instalaste IIS después del Hosting Bundle (reinstálalo y ejecuta `iisreset`).
- **Para ver el error real**: en `C:\inetpub\PulsoComercialAurora\web.config`
  cambia `stdoutLogEnabled="false"` por `"true"`, crea la carpeta `logs` con el
  mismo permiso que `App_Data` y revisa el archivo que aparece ahí. Vuelve a
  ponerlo en `false` al terminar.
- **Visual Studio no abre el `.slnx` o no encuentra .NET 10**: actualiza a
  Visual Studio 2026.
- **Publicar falla con "el archivo está en uso"**: detén el sitio en IIS (paso 7.4).
- **No conecta con la base**: revisa la cadena de conexión y, en Azure SQL, las
  reglas de red.
- **Se cierran las sesiones al reiniciar**: falta el permiso de escritura en
  `App_Data` (paso 5.3).
