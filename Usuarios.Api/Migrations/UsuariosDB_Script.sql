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
    WHERE [MigrationId] = N'20261127221004_InitialCreate'
)
BEGIN
    CREATE TABLE [HistorialCambios] (
        [Id] int NOT NULL IDENTITY,
        [UsuarioId] nvarchar(128) NOT NULL,
        [DetalleCambio] nvarchar(500) NOT NULL,
        [FechaCambio] datetime2 NOT NULL,
        CONSTRAINT [PK_HistorialCambios] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127221004_InitialCreate'
)
BEGIN
    CREATE TABLE [Perfiles] (
        [Id] int NOT NULL IDENTITY,
        [UsuarioId] nvarchar(128) NOT NULL,
        [Email] nvarchar(256) NOT NULL,
        [Nombres] nvarchar(100) NOT NULL,
        [Apellidos] nvarchar(100) NOT NULL,
        [Telefono] nvarchar(20) NULL,
        [Direccion] nvarchar(250) NULL,
        [FechaNacimiento] datetime2 NULL,
        [FechaCreacion] datetime2 NOT NULL,
        [FechaActualizacion] datetime2 NOT NULL,
        CONSTRAINT [PK_Perfiles] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127221004_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Perfiles_UsuarioId] ON [Perfiles] ([UsuarioId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127221004_InitialCreate'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261127221004_InitialCreate', N'10.0.14');
END;

COMMIT;
GO

