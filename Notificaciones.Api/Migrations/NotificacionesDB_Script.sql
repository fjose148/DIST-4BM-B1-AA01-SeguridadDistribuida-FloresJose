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
    WHERE [MigrationId] = N'20261127221009_InitialCreate'
)
BEGIN
    CREATE TABLE [EnviosCorreo] (
        [Id] int NOT NULL IDENTITY,
        [Destinatario] nvarchar(256) NOT NULL,
        [Asunto] nvarchar(256) NOT NULL,
        [Cuerpo] nvarchar(max) NOT NULL,
        [Tipo] nvarchar(50) NOT NULL,
        [Estado] nvarchar(30) NOT NULL,
        [FechaEnvio] datetime2 NOT NULL,
        [ErrorMessage] nvarchar(1000) NULL,
        CONSTRAINT [PK_EnviosCorreo] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127221009_InitialCreate'
)
BEGIN
    CREATE TABLE [PlantillasCorreo] (
        [Id] int NOT NULL IDENTITY,
        [Tipo] nvarchar(50) NOT NULL,
        [Asunto] nvarchar(256) NOT NULL,
        [CuerpoTemplate] nvarchar(max) NOT NULL,
        CONSTRAINT [PK_PlantillasCorreo] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127221009_InitialCreate'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Asunto', N'CuerpoTemplate', N'Tipo') AND [object_id] = OBJECT_ID(N'[PlantillasCorreo]'))
        SET IDENTITY_INSERT [PlantillasCorreo] ON;
    EXEC(N'INSERT INTO [PlantillasCorreo] ([Id], [Asunto], [CuerpoTemplate], [Tipo])
    VALUES (1, N''Bienvenido a Sistema Distribuido'', N''Hola {{Nombre}}, tu cuenta ha sido registrada exitosamente.'', N''Bienvenida''),
    (2, N''Recuperación de contraseña'', N''Usa el siguiente enlace para restablecer tu contraseña: {{Enlace}}'', N''Recuperacion''),
    (3, N''Actualización de perfil'', N''Tu perfil ha sido actualizado correctamente.'', N''AvisoPerfil''),
    (4, N''Cambio en autenticación de dos factores'', N''Se ha modificado la configuración 2FA de tu cuenta.'', N''Aviso2FA'')');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Asunto', N'CuerpoTemplate', N'Tipo') AND [object_id] = OBJECT_ID(N'[PlantillasCorreo]'))
        SET IDENTITY_INSERT [PlantillasCorreo] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127221009_InitialCreate'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261127221009_InitialCreate', N'10.0.14');
END;

COMMIT;
GO

