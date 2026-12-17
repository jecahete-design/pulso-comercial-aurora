IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203160332_EsquemaInicial'
)
BEGIN
    CREATE TABLE [AspNetRoles] (
        [Id] uniqueidentifier NOT NULL,
        [Name] nvarchar(256) NULL,
        [NormalizedName] nvarchar(256) NULL,
        [ConcurrencyStamp] nvarchar(max) NULL,
        CONSTRAINT [PK_AspNetRoles] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203160332_EsquemaInicial'
)
BEGIN
    CREATE TABLE [Configuracion] (
        [Id] int NOT NULL,
        [DiasLaborales] nvarchar(20) NOT NULL,
        [ZonaHoraria] nvarchar(64) NOT NULL,
        [Moneda] nvarchar(3) NOT NULL,
        [HorasJornada] int NOT NULL,
        CONSTRAINT [PK_Configuracion] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Configuracion_Unica] CHECK ([Id] = 1)
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203160332_EsquemaInicial'
)
BEGIN
    CREATE TABLE [MetasGeneralesActividad] (
        [Anio] int NOT NULL,
        [Mes] int NOT NULL,
        [Actividad] nvarchar(20) NOT NULL,
        [MetaDiaria] int NOT NULL,
        CONSTRAINT [PK_MetasGeneralesActividad] PRIMARY KEY ([Anio], [Mes], [Actividad]),
        CONSTRAINT [CK_MetasGeneralesActividad_Actividad] CHECK ([Actividad] IN ('llamadas','reuniones','visitas','propuestas','seguimientos','prospectos')),
        CONSTRAINT [CK_MetasGeneralesActividad_Meta] CHECK ([MetaDiaria] > 0)
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203160332_EsquemaInicial'
)
BEGIN
    CREATE TABLE [MetasGeneralesVentas] (
        [Anio] int NOT NULL,
        [Mes] int NOT NULL,
        [Monto] decimal(12,2) NOT NULL,
        CONSTRAINT [PK_MetasGeneralesVentas] PRIMARY KEY ([Anio], [Mes]),
        CONSTRAINT [CK_MetasGeneralesVentas_Monto] CHECK ([Monto] > 0)
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203160332_EsquemaInicial'
)
BEGIN
    CREATE TABLE [Productos] (
        [Id] uniqueidentifier NOT NULL,
        [Nombre] nvarchar(120) NOT NULL,
        [Activo] bit NOT NULL,
        [CreadoEn] datetime2 NOT NULL,
        CONSTRAINT [PK_Productos] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203160332_EsquemaInicial'
)
BEGIN
    CREATE TABLE [Usuarios] (
        [Id] uniqueidentifier NOT NULL,
        [Nombre] nvarchar(120) NOT NULL,
        [Rol] nvarchar(20) NOT NULL,
        [Activo] bit NOT NULL,
        [CreadoEn] datetime2 NOT NULL,
        [UserName] nvarchar(256) NULL,
        [NormalizedUserName] nvarchar(256) NULL,
        [Email] nvarchar(256) NULL,
        [NormalizedEmail] nvarchar(256) NULL,
        [EmailConfirmed] bit NOT NULL,
        [PasswordHash] nvarchar(max) NULL,
        [SecurityStamp] nvarchar(max) NULL,
        [ConcurrencyStamp] nvarchar(max) NULL,
        [PhoneNumber] nvarchar(max) NULL,
        [PhoneNumberConfirmed] bit NOT NULL,
        [TwoFactorEnabled] bit NOT NULL,
        [LockoutEnd] datetimeoffset NULL,
        [LockoutEnabled] bit NOT NULL,
        [AccessFailedCount] int NOT NULL,
        CONSTRAINT [PK_Usuarios] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Usuarios_Rol] CHECK ([Rol] IN ('gerente','vendedor'))
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203160332_EsquemaInicial'
)
BEGIN
    CREATE TABLE [AspNetRoleClaims] (
        [Id] int NOT NULL IDENTITY,
        [RoleId] uniqueidentifier NOT NULL,
        [ClaimType] nvarchar(max) NULL,
        [ClaimValue] nvarchar(max) NULL,
        CONSTRAINT [PK_AspNetRoleClaims] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AspNetRoleClaims_AspNetRoles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [AspNetRoles] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203160332_EsquemaInicial'
)
BEGIN
    CREATE TABLE [Actividades] (
        [Id] uniqueidentifier NOT NULL,
        [VendedorId] uniqueidentifier NOT NULL,
        [Fecha] date NOT NULL,
        [Llamadas] int NOT NULL,
        [Reuniones] int NOT NULL,
        [Visitas] int NOT NULL,
        [Propuestas] int NOT NULL,
        [Seguimientos] int NOT NULL,
        [Prospectos] int NOT NULL,
        [Notas] nvarchar(max) NOT NULL,
        [ActualizadoEn] datetime2 NOT NULL,
        CONSTRAINT [PK_Actividades] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Actividades_Llamadas] CHECK ([Llamadas] >= 0),
        CONSTRAINT [CK_Actividades_Propuestas] CHECK ([Propuestas] >= 0),
        CONSTRAINT [CK_Actividades_Prospectos] CHECK ([Prospectos] >= 0),
        CONSTRAINT [CK_Actividades_Reuniones] CHECK ([Reuniones] >= 0),
        CONSTRAINT [CK_Actividades_Seguimientos] CHECK ([Seguimientos] >= 0),
        CONSTRAINT [CK_Actividades_Visitas] CHECK ([Visitas] >= 0),
        CONSTRAINT [FK_Actividades_Usuarios_VendedorId] FOREIGN KEY ([VendedorId]) REFERENCES [Usuarios] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203160332_EsquemaInicial'
)
BEGIN
    CREATE TABLE [AjustesMetaActividad] (
        [VendedorId] uniqueidentifier NOT NULL,
        [Anio] int NOT NULL,
        [Mes] int NOT NULL,
        [Actividad] nvarchar(20) NOT NULL,
        [IncrementoDiario] int NOT NULL,
        CONSTRAINT [PK_AjustesMetaActividad] PRIMARY KEY ([VendedorId], [Anio], [Mes], [Actividad]),
        CONSTRAINT [CK_AjustesMetaActividad_Actividad] CHECK ([Actividad] IN ('llamadas','reuniones','visitas','propuestas','seguimientos','prospectos')),
        CONSTRAINT [CK_AjustesMetaActividad_Incremento] CHECK ([IncrementoDiario] > 0),
        CONSTRAINT [FK_AjustesMetaActividad_Usuarios_VendedorId] FOREIGN KEY ([VendedorId]) REFERENCES [Usuarios] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203160332_EsquemaInicial'
)
BEGIN
    CREATE TABLE [AjustesMetaVentas] (
        [VendedorId] uniqueidentifier NOT NULL,
        [Anio] int NOT NULL,
        [Mes] int NOT NULL,
        [Incremento] decimal(12,2) NOT NULL,
        CONSTRAINT [PK_AjustesMetaVentas] PRIMARY KEY ([VendedorId], [Anio], [Mes]),
        CONSTRAINT [CK_AjustesMetaVentas_Incremento] CHECK ([Incremento] > 0),
        CONSTRAINT [FK_AjustesMetaVentas_Usuarios_VendedorId] FOREIGN KEY ([VendedorId]) REFERENCES [Usuarios] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203160332_EsquemaInicial'
)
BEGIN
    CREATE TABLE [AspNetUserClaims] (
        [Id] int NOT NULL IDENTITY,
        [UserId] uniqueidentifier NOT NULL,
        [ClaimType] nvarchar(max) NULL,
        [ClaimValue] nvarchar(max) NULL,
        CONSTRAINT [PK_AspNetUserClaims] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AspNetUserClaims_Usuarios_UserId] FOREIGN KEY ([UserId]) REFERENCES [Usuarios] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203160332_EsquemaInicial'
)
BEGIN
    CREATE TABLE [AspNetUserLogins] (
        [LoginProvider] nvarchar(450) NOT NULL,
        [ProviderKey] nvarchar(450) NOT NULL,
        [ProviderDisplayName] nvarchar(max) NULL,
        [UserId] uniqueidentifier NOT NULL,
        CONSTRAINT [PK_AspNetUserLogins] PRIMARY KEY ([LoginProvider], [ProviderKey]),
        CONSTRAINT [FK_AspNetUserLogins_Usuarios_UserId] FOREIGN KEY ([UserId]) REFERENCES [Usuarios] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203160332_EsquemaInicial'
)
BEGIN
    CREATE TABLE [AspNetUserRoles] (
        [UserId] uniqueidentifier NOT NULL,
        [RoleId] uniqueidentifier NOT NULL,
        CONSTRAINT [PK_AspNetUserRoles] PRIMARY KEY ([UserId], [RoleId]),
        CONSTRAINT [FK_AspNetUserRoles_AspNetRoles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [AspNetRoles] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_AspNetUserRoles_Usuarios_UserId] FOREIGN KEY ([UserId]) REFERENCES [Usuarios] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203160332_EsquemaInicial'
)
BEGIN
    CREATE TABLE [AspNetUserTokens] (
        [UserId] uniqueidentifier NOT NULL,
        [LoginProvider] nvarchar(450) NOT NULL,
        [Name] nvarchar(450) NOT NULL,
        [Value] nvarchar(max) NULL,
        CONSTRAINT [PK_AspNetUserTokens] PRIMARY KEY ([UserId], [LoginProvider], [Name]),
        CONSTRAINT [FK_AspNetUserTokens_Usuarios_UserId] FOREIGN KEY ([UserId]) REFERENCES [Usuarios] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203160332_EsquemaInicial'
)
BEGIN
    CREATE TABLE [Ventas] (
        [Id] uniqueidentifier NOT NULL,
        [VendedorId] uniqueidentifier NOT NULL,
        [Fecha] date NOT NULL,
        [Cliente] nvarchar(160) NOT NULL,
        [ProductoId] uniqueidentifier NOT NULL,
        [Monto] decimal(12,2) NOT NULL,
        [Notas] nvarchar(500) NULL,
        [CreadoEn] datetime2 NOT NULL,
        CONSTRAINT [PK_Ventas] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Ventas_Monto] CHECK ([Monto] > 0),
        CONSTRAINT [FK_Ventas_Productos_ProductoId] FOREIGN KEY ([ProductoId]) REFERENCES [Productos] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Ventas_Usuarios_VendedorId] FOREIGN KEY ([VendedorId]) REFERENCES [Usuarios] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203160332_EsquemaInicial'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'DiasLaborales', N'HorasJornada', N'Moneda', N'ZonaHoraria') AND [object_id] = OBJECT_ID(N'[Configuracion]'))
        SET IDENTITY_INSERT [Configuracion] ON;
    EXEC(N'INSERT INTO [Configuracion] ([Id], [DiasLaborales], [HorasJornada], [Moneda], [ZonaHoraria])
    VALUES (1, N''1,2,3,4,5'', 8, N''USD'', N''America/Panama'')');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'DiasLaborales', N'HorasJornada', N'Moneda', N'ZonaHoraria') AND [object_id] = OBJECT_ID(N'[Configuracion]'))
        SET IDENTITY_INSERT [Configuracion] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203160332_EsquemaInicial'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Actividades_VendedorId_Fecha] ON [Actividades] ([VendedorId], [Fecha]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203160332_EsquemaInicial'
)
BEGIN
    CREATE INDEX [IX_AspNetRoleClaims_RoleId] ON [AspNetRoleClaims] ([RoleId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203160332_EsquemaInicial'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [RoleNameIndex] ON [AspNetRoles] ([NormalizedName]) WHERE [NormalizedName] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203160332_EsquemaInicial'
)
BEGIN
    CREATE INDEX [IX_AspNetUserClaims_UserId] ON [AspNetUserClaims] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203160332_EsquemaInicial'
)
BEGIN
    CREATE INDEX [IX_AspNetUserLogins_UserId] ON [AspNetUserLogins] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203160332_EsquemaInicial'
)
BEGIN
    CREATE INDEX [IX_AspNetUserRoles_RoleId] ON [AspNetUserRoles] ([RoleId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203160332_EsquemaInicial'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Productos_Nombre] ON [Productos] ([Nombre]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203160332_EsquemaInicial'
)
BEGIN
    CREATE INDEX [EmailIndex] ON [Usuarios] ([NormalizedEmail]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203160332_EsquemaInicial'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UserNameIndex] ON [Usuarios] ([NormalizedUserName]) WHERE [NormalizedUserName] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203160332_EsquemaInicial'
)
BEGIN
    CREATE INDEX [IX_Ventas_ProductoId] ON [Ventas] ([ProductoId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203160332_EsquemaInicial'
)
BEGIN
    CREATE INDEX [IX_Ventas_VendedorId_Fecha] ON [Ventas] ([VendedorId], [Fecha]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203160332_EsquemaInicial'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261203160332_EsquemaInicial', N'10.0.15');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215185332_ClientesReunionesPropuestas'
)
BEGIN
    CREATE TABLE [DetallesActividad] (
        [Id] uniqueidentifier NOT NULL,
        [RegistroId] uniqueidentifier NOT NULL,
        [Actividad] nvarchar(20) NOT NULL,
        [Orden] int NOT NULL,
        [Cliente] nvarchar(160) NOT NULL,
        CONSTRAINT [PK_DetallesActividad] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_DetallesActividad_Actividad] CHECK ([Actividad] IN ('reuniones','propuestas')),
        CONSTRAINT [FK_DetallesActividad_Actividades_RegistroId] FOREIGN KEY ([RegistroId]) REFERENCES [Actividades] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215185332_ClientesReunionesPropuestas'
)
BEGIN
    CREATE TABLE [DetallesActividadServicios] (
        [DetalleId] uniqueidentifier NOT NULL,
        [ProductoId] uniqueidentifier NOT NULL,
        CONSTRAINT [PK_DetallesActividadServicios] PRIMARY KEY ([DetalleId], [ProductoId]),
        CONSTRAINT [FK_DetallesActividadServicios_DetallesActividad_DetalleId] FOREIGN KEY ([DetalleId]) REFERENCES [DetallesActividad] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_DetallesActividadServicios_Productos_ProductoId] FOREIGN KEY ([ProductoId]) REFERENCES [Productos] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215185332_ClientesReunionesPropuestas'
)
BEGIN
    CREATE UNIQUE INDEX [IX_DetallesActividad_RegistroId_Actividad_Orden] ON [DetallesActividad] ([RegistroId], [Actividad], [Orden]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215185332_ClientesReunionesPropuestas'
)
BEGIN
    CREATE INDEX [IX_DetallesActividadServicios_ProductoId] ON [DetallesActividadServicios] ([ProductoId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215185332_ClientesReunionesPropuestas'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261215185332_ClientesReunionesPropuestas', N'10.0.15');
END;

COMMIT;
GO

