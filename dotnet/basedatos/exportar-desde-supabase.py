#!/usr/bin/env python3
"""Genera el script T-SQL que copia los datos de Supabase a SQL Server.

Lee las tablas de Supabase con la clave secreta (solo lectura) y escribe
`basedatos/datos/importar-datos-supabase.sql`. Ese archivo tiene datos reales
del negocio (nombres, correos, clientes, montos): no se sube a GitHub.

Uso (desde la raíz del repositorio, con .env.local presente):

    python3 dotnet/basedatos/exportar-desde-supabase.py

Variables que lee de .env.local o del entorno:
    NEXT_PUBLIC_SUPABASE_URL, SUPABASE_SECRET_KEY

El script generado:
- Es una sola transacción: o entra todo o no entra nada.
- Se puede ejecutar más de una vez: no duplica filas.
- Une usuarios por correo y productos por nombre, así que respeta lo que ya
  exista en SQL Server (por ejemplo, el gerente creado en el primer arranque).
- Los usuarios llegan SIN contraseña: Supabase no entrega las contraseñas.
"""

import json
import math
import os
import re
import sys
import urllib.error
import urllib.request
from datetime import datetime, timezone
from pathlib import Path

RAIZ = Path(__file__).resolve().parents[2]
SALIDA = Path(__file__).resolve().parent / "datos" / "importar-datos-supabase.sql"
COMPLETO = Path(__file__).resolve().parent / "datos" / "base-completa-con-datos.sql"
ESQUEMA = Path(__file__).resolve().parent / "crear-o-actualizar.sql"
ACTIVIDADES = ["llamadas", "reuniones", "visitas", "propuestas", "seguimientos", "prospectos"]
LOTE = 500


def variable(nombre):
    if os.environ.get(nombre):
        return os.environ[nombre]
    env = RAIZ / ".env.local"
    if env.exists():
        for linea in env.read_text(encoding="utf-8").splitlines():
            if linea.startswith(nombre + "="):
                return linea.split("=", 1)[1].strip().strip('"')
    sys.exit(f"Falta {nombre} en .env.local o en el entorno.")


URL = variable("NEXT_PUBLIC_SUPABASE_URL").rstrip("/")
CLAVE = variable("SUPABASE_SECRET_KEY")


def leer(tabla, orden):
    """Todas las filas de una tabla, en páginas de 1000. None si no existe."""
    filas, desde = [], 0
    while True:
        peticion = urllib.request.Request(
            f"{URL}/rest/v1/{tabla}?select=*&order={orden}&offset={desde}&limit=1000",
            headers={"apikey": CLAVE, "Authorization": f"Bearer {CLAVE}", "Accept": "application/json"},
        )
        try:
            with urllib.request.urlopen(peticion, timeout=60) as r:
                pagina = json.load(r)
        except urllib.error.HTTPError as e:
            cuerpo = e.read().decode("utf-8", "replace")
            if e.code == 404 or "PGRST205" in cuerpo or "42P01" in cuerpo:
                return None
            sys.exit(f"Supabase respondió {e.code} al leer {tabla}: {cuerpo[:300]}")
        filas += pagina
        if len(pagina) < 1000:
            return filas
        desde += 1000


# ---------- Conversión de valores a T-SQL ----------

def texto(v):
    return "NULL" if v is None else "N'" + str(v).replace("'", "''") + "'"


def entero(v):
    return "NULL" if v is None else str(int(v))


def decimal(v):
    return "NULL" if v is None else f"{float(v):.2f}"


def bit(v):
    return "1" if v else "0"


def guid(v):
    if not re.fullmatch(r"[0-9a-fA-F-]{36}", str(v)):
        sys.exit(f"Identificador inesperado: {v!r}")
    return f"'{v}'"


def fecha(v):
    if not re.fullmatch(r"\d{4}-\d{2}-\d{2}", str(v)):
        sys.exit(f"Fecha inesperada: {v!r}")
    return f"'{v}'"


def instante(v):
    """timestamptz de Postgres → datetime2 en UTC."""
    m = re.fullmatch(r"(\d{4}-\d{2}-\d{2})[T ](\d{2}:\d{2}:\d{2})(?:\.(\d+))?(Z|[+-]\d{2}(?::?\d{2})?)?", str(v))
    if not m:
        sys.exit(f"Fecha y hora inesperada: {v!r}")
    base, hora, fraccion, zona = m.groups()
    micro = (fraccion or "0")[:6].ljust(6, "0")
    zona = zona or "+00:00"
    if zona == "Z":
        zona = "+00:00"
    elif len(zona) == 3:
        zona += ":00"
    elif ":" not in zona:
        zona = zona[:3] + ":" + zona[3:]
    utc = datetime.fromisoformat(f"{base}T{hora}.{micro}{zona}").astimezone(timezone.utc)
    return "'" + utc.strftime("%Y-%m-%dT%H:%M:%S.%f") + "'"


def insertar(salida, tabla, columnas, filas):
    for i in range(0, len(filas), LOTE):
        salida.append(f"INSERT INTO {tabla} ({', '.join(columnas)}) VALUES")
        salida.append(",\n".join("  (" + ", ".join(f) + ")" for f in filas[i : i + LOTE]) + ";")


# ---------- Lectura ----------

def main():
    print("Leyendo Supabase…")
    usuarios = leer("usuarios", "creado_en")
    if usuarios is None:
        sys.exit("No se encontró la tabla usuarios. Revisa la URL de Supabase.")
    productos = leer("productos", "creado_en")
    actividades = leer("actividades", "fecha")
    ventas = leer("ventas", "fecha")
    configuracion = (leer("configuracion", "id") or [{}])[0]

    generales_ventas = leer("metas_generales_ventas", "anio,mes")
    generales_actividad = leer("metas_generales_actividad", "anio,mes")
    ajustes_ventas = leer("ajustes_meta_ventas", "anio,mes")
    ajustes_actividad = leer("ajustes_meta_actividad", "anio,mes")
    con_0002 = generales_ventas is not None

    convertidas_semanales = 0
    if not con_0002:
        # Supabase sin la migración 0002: metas por persona. Se convierten
        # igual que en 0002: meta general = la menor del equipo y ajuste = la
        # diferencia. Una meta solo semanal pasa a diaria = semanal / 5
        # (redondeada hacia arriba).
        metas_ventas = leer("metas_ventas", "anio,mes") or []
        metas_actividad = leer("metas_actividad", "anio,mes") or []
        generales_ventas, ajustes_ventas = [], []
        por_periodo = {}
        for m in metas_ventas:
            por_periodo.setdefault((m["anio"], m["mes"]), []).append(m)
        for (anio, mes), lista in sorted(por_periodo.items()):
            minimo = min(float(m["monto"]) for m in lista)
            generales_ventas.append({"anio": anio, "mes": mes, "monto": minimo})
            for m in lista:
                if float(m["monto"]) > minimo:
                    ajustes_ventas.append({"vendedor_id": m["vendedor_id"], "anio": anio, "mes": mes,
                                           "incremento": float(m["monto"]) - minimo})
        generales_actividad, ajustes_actividad = [], []
        por_periodo = {}
        for m in metas_actividad:
            diaria = m.get("meta_diaria")
            if diaria is None and m.get("meta_semanal"):
                diaria = math.ceil(m["meta_semanal"] / 5)
                convertidas_semanales += 1
            if diaria:
                por_periodo.setdefault((m["anio"], m["mes"], m["actividad"]), []).append((m["vendedor_id"], diaria))
        for (anio, mes, act), lista in sorted(por_periodo.items()):
            minimo = min(d for _, d in lista)
            generales_actividad.append({"anio": anio, "mes": mes, "actividad": act, "meta_diaria": minimo})
            for vendedor, d in lista:
                if d > minimo:
                    ajustes_actividad.append({"vendedor_id": vendedor, "anio": anio, "mes": mes,
                                              "actividad": act, "incremento_diario": d - minimo})

    # ---------- Escritura ----------
    s = []
    s.append(f"-- Pulso Comercial Aurora: datos importados desde Supabase")
    s.append(f"-- Generado el {datetime.now(timezone.utc):%Y-%m-%d %H:%M} UTC con dotnet/basedatos/exportar-desde-supabase.py")
    s.append("-- CONTIENE DATOS REALES DEL NEGOCIO: no lo subas a GitHub ni lo compartas.")
    s.append("--")
    s.append("-- Ejecútalo en SQL Server Management Studio sobre la base PulsoComercialAurora,")
    s.append("-- DESPUÉS de que existan las tablas (primer arranque del sitio o")
    s.append("-- basedatos/crear-o-actualizar.sql). Se puede ejecutar más de una vez.")
    s.append("-- Los usuarios llegan sin contraseña: al abrir el sitio aparece la pantalla")
    s.append("-- para darle contraseña al gerente; él asigna las demás desde Usuarios.")
    s.append("")
    s.append("SET NOCOUNT ON;")
    s.append("SET XACT_ABORT ON;")
    s.append("IF OBJECT_ID(N'dbo.Usuarios') IS NULL OR OBJECT_ID(N'dbo.MetasGeneralesVentas') IS NULL")
    s.append("    THROW 50000, N'Faltan las tablas. Abre el sitio una vez o ejecuta basedatos/crear-o-actualizar.sql antes de este script.', 1;")
    s.append("DROP TABLE IF EXISTS #Usuarios, #MapaUsuarios, #Productos, #MapaProductos, #Actividades, #Ventas,")
    s.append("    #MetasVentas, #MetasActividad, #AjustesVentas, #AjustesActividad;")
    s.append("BEGIN TRANSACTION;")
    s.append("")

    # Usuarios
    s.append("-- 1. Usuarios (se unen por correo con los que ya existan)")
    s.append("CREATE TABLE #Usuarios (IdOrigen uniqueidentifier PRIMARY KEY, Nombre nvarchar(120) COLLATE DATABASE_DEFAULT, Correo nvarchar(256) COLLATE DATABASE_DEFAULT, Rol nvarchar(20) COLLATE DATABASE_DEFAULT, Activo bit, CreadoEn datetime2);")
    insertar(s, "#Usuarios", ["IdOrigen", "Nombre", "Correo", "Rol", "Activo", "CreadoEn"], [
        [guid(u["id"]), texto(u["nombre"][:120]), texto(u["correo"].strip().lower()), texto(u["rol"]),
         bit(u["activo"]), instante(u["creado_en"])] for u in usuarios
    ])
    s.append("""INSERT INTO dbo.Usuarios (Id, Nombre, Rol, Activo, CreadoEn, UserName, NormalizedUserName, Email, NormalizedEmail,
    EmailConfirmed, PasswordHash, SecurityStamp, ConcurrencyStamp, PhoneNumberConfirmed, TwoFactorEnabled, LockoutEnabled, AccessFailedCount)
SELECT o.IdOrigen, o.Nombre, o.Rol, o.Activo, o.CreadoEn, o.Correo, UPPER(o.Correo), o.Correo, UPPER(o.Correo),
    1, NULL, UPPER(REPLACE(CONVERT(nvarchar(36), NEWID()), '-', '')), CONVERT(nvarchar(36), NEWID()), 0, 0, 1, 0
FROM #Usuarios o
WHERE NOT EXISTS (SELECT 1 FROM dbo.Usuarios u WHERE u.NormalizedEmail = UPPER(o.Correo))
  AND NOT EXISTS (SELECT 1 FROM dbo.Usuarios u WHERE u.Id = o.IdOrigen);
PRINT CONCAT('Usuarios nuevos: ', @@ROWCOUNT);
SELECT o.IdOrigen, u.Id AS IdDestino INTO #MapaUsuarios
FROM #Usuarios o JOIN dbo.Usuarios u ON u.NormalizedEmail = UPPER(o.Correo);
""")

    # Productos
    s.append("-- 2. Productos (se unen por nombre)")
    s.append("CREATE TABLE #Productos (IdOrigen uniqueidentifier PRIMARY KEY, Nombre nvarchar(120) COLLATE DATABASE_DEFAULT, Activo bit, CreadoEn datetime2);")
    insertar(s, "#Productos", ["IdOrigen", "Nombre", "Activo", "CreadoEn"], [
        [guid(p["id"]), texto(p["nombre"].strip()[:120]), bit(p["activo"]), instante(p["creado_en"])] for p in productos or []
    ])
    s.append("""INSERT INTO dbo.Productos (Id, Nombre, Activo, CreadoEn)
SELECT o.IdOrigen, o.Nombre, o.Activo, o.CreadoEn FROM #Productos o
WHERE NOT EXISTS (SELECT 1 FROM dbo.Productos p WHERE p.Nombre = o.Nombre OR p.Id = o.IdOrigen);
PRINT CONCAT('Productos nuevos: ', @@ROWCOUNT);
SELECT o.IdOrigen, p.Id AS IdDestino INTO #MapaProductos
FROM #Productos o JOIN dbo.Productos p ON p.Nombre = o.Nombre;
""")

    # Actividades
    s.append("-- 3. Actividad diaria (una fila por persona y día)")
    s.append("CREATE TABLE #Actividades (Id uniqueidentifier, VendedorOrigen uniqueidentifier, Fecha date, Llamadas int, Reuniones int, Visitas int, Propuestas int, Seguimientos int, Prospectos int, Notas nvarchar(max) COLLATE DATABASE_DEFAULT, ActualizadoEn datetime2);")
    filas = []
    for a in actividades or []:
        notas = a.get("notas") or {}
        notas = {k: v for k, v in notas.items() if k in ACTIVIDADES and isinstance(v, str) and v.strip()}
        filas.append([guid(a["id"]), guid(a["vendedor_id"]), fecha(a["fecha"])]
                     + [entero(a.get(k) or 0) for k in ACTIVIDADES]
                     + [texto(json.dumps(notas, ensure_ascii=False)), instante(a["actualizado_en"])])
    insertar(s, "#Actividades", ["Id", "VendedorOrigen", "Fecha", "Llamadas", "Reuniones", "Visitas", "Propuestas",
                                 "Seguimientos", "Prospectos", "Notas", "ActualizadoEn"], filas)
    s.append("""INSERT INTO dbo.Actividades (Id, VendedorId, Fecha, Llamadas, Reuniones, Visitas, Propuestas, Seguimientos, Prospectos, Notas, ActualizadoEn)
SELECT o.Id, m.IdDestino, o.Fecha, o.Llamadas, o.Reuniones, o.Visitas, o.Propuestas, o.Seguimientos, o.Prospectos, o.Notas, o.ActualizadoEn
FROM #Actividades o JOIN #MapaUsuarios m ON m.IdOrigen = o.VendedorOrigen
WHERE NOT EXISTS (SELECT 1 FROM dbo.Actividades a WHERE (a.VendedorId = m.IdDestino AND a.Fecha = o.Fecha) OR a.Id = o.Id);
PRINT CONCAT('Días de actividad nuevos: ', @@ROWCOUNT);
""")

    # Ventas
    s.append("-- 4. Ventas")
    s.append("CREATE TABLE #Ventas (Id uniqueidentifier, VendedorOrigen uniqueidentifier, Fecha date, Cliente nvarchar(160) COLLATE DATABASE_DEFAULT, ProductoOrigen uniqueidentifier, Monto decimal(12,2), Notas nvarchar(500) COLLATE DATABASE_DEFAULT, CreadoEn datetime2);")
    insertar(s, "#Ventas", ["Id", "VendedorOrigen", "Fecha", "Cliente", "ProductoOrigen", "Monto", "Notas", "CreadoEn"], [
        [guid(v["id"]), guid(v["vendedor_id"]), fecha(v["fecha"]), texto(v["cliente"].strip()[:160]), guid(v["producto_id"]),
         decimal(v["monto"]), texto((v.get("notas") or "").strip()[:500] or None), instante(v["creado_en"])]
        for v in ventas or []
    ])
    s.append("""INSERT INTO dbo.Ventas (Id, VendedorId, Fecha, Cliente, ProductoId, Monto, Notas, CreadoEn)
SELECT o.Id, mu.IdDestino, o.Fecha, o.Cliente, mp.IdDestino, o.Monto, o.Notas, o.CreadoEn
FROM #Ventas o
JOIN #MapaUsuarios mu ON mu.IdOrigen = o.VendedorOrigen
JOIN #MapaProductos mp ON mp.IdOrigen = o.ProductoOrigen
WHERE NOT EXISTS (SELECT 1 FROM dbo.Ventas v WHERE v.Id = o.Id);
PRINT CONCAT('Ventas nuevas: ', @@ROWCOUNT);
""")

    # Metas
    s.append("-- 5. Metas generales y ajustes individuales (no reemplaza las que ya existan)")
    s.append("CREATE TABLE #MetasVentas (Anio int, Mes int, Monto decimal(12,2));")
    insertar(s, "#MetasVentas", ["Anio", "Mes", "Monto"],
             [[entero(m["anio"]), entero(m["mes"]), decimal(m["monto"])] for m in generales_ventas])
    s.append("""INSERT INTO dbo.MetasGeneralesVentas (Anio, Mes, Monto)
SELECT o.Anio, o.Mes, o.Monto FROM #MetasVentas o
WHERE NOT EXISTS (SELECT 1 FROM dbo.MetasGeneralesVentas g WHERE g.Anio = o.Anio AND g.Mes = o.Mes);
PRINT CONCAT('Metas generales de ventas nuevas: ', @@ROWCOUNT);
""")
    s.append("CREATE TABLE #MetasActividad (Anio int, Mes int, Actividad nvarchar(20) COLLATE DATABASE_DEFAULT, MetaDiaria int);")
    insertar(s, "#MetasActividad", ["Anio", "Mes", "Actividad", "MetaDiaria"],
             [[entero(m["anio"]), entero(m["mes"]), texto(m["actividad"]), entero(m["meta_diaria"])] for m in generales_actividad])
    s.append("""INSERT INTO dbo.MetasGeneralesActividad (Anio, Mes, Actividad, MetaDiaria)
SELECT o.Anio, o.Mes, o.Actividad, o.MetaDiaria FROM #MetasActividad o
WHERE NOT EXISTS (SELECT 1 FROM dbo.MetasGeneralesActividad g WHERE g.Anio = o.Anio AND g.Mes = o.Mes AND g.Actividad = o.Actividad);
PRINT CONCAT('Metas generales de actividad nuevas: ', @@ROWCOUNT);
""")
    s.append("CREATE TABLE #AjustesVentas (VendedorOrigen uniqueidentifier, Anio int, Mes int, Incremento decimal(12,2));")
    insertar(s, "#AjustesVentas", ["VendedorOrigen", "Anio", "Mes", "Incremento"],
             [[guid(a["vendedor_id"]), entero(a["anio"]), entero(a["mes"]), decimal(a["incremento"])] for a in ajustes_ventas or []])
    s.append("""INSERT INTO dbo.AjustesMetaVentas (VendedorId, Anio, Mes, Incremento)
SELECT m.IdDestino, o.Anio, o.Mes, o.Incremento FROM #AjustesVentas o JOIN #MapaUsuarios m ON m.IdOrigen = o.VendedorOrigen
WHERE NOT EXISTS (SELECT 1 FROM dbo.AjustesMetaVentas a WHERE a.VendedorId = m.IdDestino AND a.Anio = o.Anio AND a.Mes = o.Mes);
PRINT CONCAT('Ajustes de meta de ventas nuevos: ', @@ROWCOUNT);
""")
    s.append("CREATE TABLE #AjustesActividad (VendedorOrigen uniqueidentifier, Anio int, Mes int, Actividad nvarchar(20) COLLATE DATABASE_DEFAULT, IncrementoDiario int);")
    insertar(s, "#AjustesActividad", ["VendedorOrigen", "Anio", "Mes", "Actividad", "IncrementoDiario"],
             [[guid(a["vendedor_id"]), entero(a["anio"]), entero(a["mes"]), texto(a["actividad"]), entero(a["incremento_diario"])]
              for a in ajustes_actividad or []])
    s.append("""INSERT INTO dbo.AjustesMetaActividad (VendedorId, Anio, Mes, Actividad, IncrementoDiario)
SELECT m.IdDestino, o.Anio, o.Mes, o.Actividad, o.IncrementoDiario FROM #AjustesActividad o JOIN #MapaUsuarios m ON m.IdOrigen = o.VendedorOrigen
WHERE NOT EXISTS (SELECT 1 FROM dbo.AjustesMetaActividad a WHERE a.VendedorId = m.IdDestino AND a.Anio = o.Anio AND a.Mes = o.Mes AND a.Actividad = o.Actividad);
PRINT CONCAT('Ajustes de meta de actividad nuevos: ', @@ROWCOUNT);
""")

    # Configuración
    zona = configuracion.get("zona_horaria") or "America/Panama"
    moneda = configuracion.get("moneda") or "USD"
    s.append("-- 6. Configuración: lunes a viernes, 8 horas, zona horaria y moneda de Supabase")
    s.append(f"UPDATE dbo.Configuracion SET DiasLaborales = N'1,2,3,4,5', HorasJornada = 8, ZonaHoraria = {texto(zona)}, Moneda = {texto(moneda)} WHERE Id = 1;")
    s.append("")
    s.append("COMMIT TRANSACTION;")
    s.append("PRINT N'Importación terminada.';")
    s.append("")

    SALIDA.parent.mkdir(parents=True, exist_ok=True)
    SALIDA.write_text("\n".join(s), encoding="utf-8-sig")
    # Versión en un solo archivo: tablas (idempotente) + datos.
    esquema = ESQUEMA.read_text(encoding="utf-8-sig")
    COMPLETO.write_text(
        "-- Pulso Comercial Aurora: tablas + datos de Supabase en un solo archivo.\n"
        "-- CONTIENE DATOS REALES DEL NEGOCIO: no lo subas a GitHub ni lo compartas.\n"
        "-- Ejecútalo sobre una base vacía (o existente) llamada PulsoComercialAurora.\n\n"
        + esquema.rstrip() + "\nGO\n\n" + "\n".join(s),
        encoding="utf-8-sig",
    )

    print(f"Origen: Supabase {'con' if con_0002 else 'sin'} la migración 0002 (metas generales).")
    print(f"Usuarios: {len(usuarios)}  Productos: {len(productos or [])}  Días de actividad: {len(actividades or [])}  Ventas: {len(ventas or [])}")
    print(f"Metas generales: {len(generales_ventas)} de ventas, {len(generales_actividad)} de actividad. "
          f"Ajustes: {len(ajustes_ventas or [])} de ventas, {len(ajustes_actividad or [])} de actividad.")
    if convertidas_semanales:
        print(f"Metas solo semanales convertidas a diarias (semanal / 5): {convertidas_semanales}")
    print(f"Escrito: {SALIDA.relative_to(RAIZ)}")
    print(f"Escrito: {COMPLETO.relative_to(RAIZ)} (tablas + datos)")


if __name__ == "__main__":
    main()
